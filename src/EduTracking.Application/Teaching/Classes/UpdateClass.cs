using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// A class nobody has joined can be reshaped freely, so its meetings are thrown away
/// and generated again. Once a student is in, only the label, the size and whether it
/// is still open may change: moving a class out from under its members is never right.
/// </summary>
public sealed record UpdateClassCommand(Guid TeacherId, ClassGroupFormViewModel Form) : ICommand<GroupResult>;

internal sealed class UpdateClassCommandHandler(IApplicationDbContext db, AccountManager accounts, ClassGroupSupport shared) : ICommandHandler<UpdateClassCommand, GroupResult>
{
    public async Task<GroupResult> Handle(UpdateClassCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var form = request.Form;

        var group = await db.ClassGroups.FirstOrDefaultAsync(g => g.Id == form.Id && g.TeacherId == teacherId);
        if (group is null)
        {
            return GroupResult.Fail(T("That class no longer exists."));
        }

        var teacher = await shared.LoadTeacherAsync(teacherId, form.SubjectId, group.SubjectId);
        if (teacher is null)
        {
            return GroupResult.Fail(T("Your teacher profile is missing. Ask an admin to check your account."));
        }

        var days = ClassGroupSupport.Ticked(form);
        if (ClassGroupSupport.Validate(form, days) is { } invalid)
        {
            return GroupResult.Fail(invalid);
        }

        if (form.MaxStudents < group.MembersCount)
        {
            return GroupResult.Fail(T("{0} students have already joined, so the limit cannot go below that.", group.MembersCount));
        }

        var attended = await db.SessionParticipants.AnyAsync(p => p.Session.ClassGroupId == group.Id);
        var locked = group.MembersCount > 0 || attended;

        if (locked)
        {
            if (await shared.ScheduleChangedAsync(group, form, days))
            {
                return GroupResult.Fail(
                    T("Students have already joined this class, so its subject, grade and times are fixed. Create a new class for a different schedule."));
            }

            ClassGroupSupport.ApplyOpenFields(group, form);
            await db.SaveChangesAsync();

            return GroupResult.Ok(group.Id, T("Class updated."));
        }

        if (!teacher.TeachesSubject)
        {
            return GroupResult.Fail(T("Pick one of the subjects you are assigned to teach."));
        }

        if (await shared.OutsideWorkingHoursAsync(teacherId, form, days) is { } outside)
        {
            return GroupResult.Fail(outside);
        }

        var plan = await shared.PlanAsync(teacherId, teacher.Clock, form, days, excludeGroupId: group.Id);
        if (plan.Error is not null)
        {
            return GroupResult.Fail(plan.Error);
        }

        return await accounts.InTransactionAsync(async () =>
        {
            // Sessions first: a slot may not be deleted while one still points at it.
            await db.Sessions.Where(s => s.ClassGroupId == group.Id).ExecuteDeleteAsync();
            await db.TeacherSlots.Where(s => s.ClassGroupSchedule!.ClassGroupId == group.Id).ExecuteDeleteAsync();
            await db.ClassGroupSchedules.Where(s => s.ClassGroupId == group.Id).ExecuteDeleteAsync();

            group.SubjectId = form.SubjectId;
            group.GradeLevel = form.GradeLevel;
            group.Kind = form.Kind;
            group.StartDate = form.StartDate;
            group.EndDate = form.EndDate;
            group.RepeatsWeekly = form.RepeatsWeekly;
            ClassGroupSupport.ApplyOpenFields(group, form);

            var schedule = shared.AddSchedule(group.Id, days);
            await db.SaveChangesAsync();

            shared.Materialise(group, schedule, plan.Occurrences, teacher.HourlyRate);
            await db.SaveChangesAsync();

            return GroupResult.Ok(group.Id, ClassGroupSupport.Describe(plan));
        }, r => r.Succeeded);
    }
}
