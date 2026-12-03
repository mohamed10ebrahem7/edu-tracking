using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;

namespace EduTracking.Application.Teaching;

public sealed record CreateClassCommand(Guid TeacherId, ClassGroupFormViewModel Form) : ICommand<GroupResult>;

internal sealed class CreateClassCommandHandler(IApplicationDbContext db, AccountManager accounts, ClassGroupSupport shared) : ICommandHandler<CreateClassCommand, GroupResult>
{
    public async Task<GroupResult> Handle(CreateClassCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var form = request.Form;

        var teacher = await shared.LoadTeacherAsync(teacherId, form.SubjectId);
        if (teacher is null)
        {
            return GroupResult.Fail(T("Your teacher profile is missing. Ask an admin to check your account."));
        }

        var days = ClassGroupSupport.Ticked(form);
        if (ClassGroupSupport.Validate(form, days) is { } invalid)
        {
            return GroupResult.Fail(invalid);
        }

        if (!teacher.TeachesSubject)
        {
            return GroupResult.Fail(T("Pick one of the subjects you are assigned to teach."));
        }

        if (await shared.OutsideWorkingHoursAsync(teacherId, form, days) is { } outside)
        {
            return GroupResult.Fail(outside);
        }

        var plan = await shared.PlanAsync(teacherId, teacher.Clock, form, days, excludeGroupId: null);
        if (plan.Error is not null)
        {
            return GroupResult.Fail(plan.Error);
        }

        return await accounts.InTransactionAsync(async () =>
        {
            var group = new ClassGroup
            {
                TeacherId = teacherId,
                SubjectId = form.SubjectId,
                GradeLevel = form.GradeLevel,
                Kind = form.Kind,
                Title = ClassGroupSupport.Clean(form.Title),
                MaxStudents = form.MaxStudents,
                StartDate = form.StartDate,
                EndDate = form.EndDate,
                RepeatsWeekly = form.RepeatsWeekly,
                IsOpenForEnrollment = form.IsOpenForEnrollment
            };

            db.ClassGroups.Add(group);
            await db.SaveChangesAsync();

            var schedule = shared.AddSchedule(group.Id, days);
            await db.SaveChangesAsync();

            shared.Materialise(group, schedule, plan.Occurrences, teacher.HourlyRate);
            await db.SaveChangesAsync();

            return GroupResult.Ok(group.Id, ClassGroupSupport.Describe(plan));
        }, r => r.Succeeded);
    }
}
