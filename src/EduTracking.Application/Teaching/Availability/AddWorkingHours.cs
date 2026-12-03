using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record AddWorkingHoursCommand(Guid TeacherId, WorkingHoursInput Input) : ICommand<GroupResult>;

internal sealed class AddWorkingHoursCommandHandler(IApplicationDbContext db, TeacherAvailabilitySupport shared) : ICommandHandler<AddWorkingHoursCommand, GroupResult>
{
    public async Task<GroupResult> Handle(AddWorkingHoursCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var input = request.Input;

        if (input.EndTime <= input.StartTime)
        {
            return GroupResult.Fail(T("The end time has to be after the start time."));
        }

        var clock = await shared.ClockAsync(teacherId);

        var clashes = await db.TeacherAvailabilities
            .AnyAsync(a => a.TeacherId == teacherId
                && a.IsActive
                && a.DayOfWeek == input.DayOfWeek
                && a.StartTime < input.EndTime
                && a.EndTime > input.StartTime);

        if (clashes)
        {
            return GroupResult.Fail(T("You already have working hours covering part of that {0}.", input.DayOfWeek));
        }

        db.TeacherAvailabilities.Add(new TeacherWeeklyAvailability
        {
            TeacherId = teacherId,
            DayOfWeek = input.DayOfWeek,
            StartTime = input.StartTime,
            EndTime = input.EndTime,
            SlotMinutes = input.SlotMinutes,
            EffectiveFrom = clock.Today(),
            IsActive = true
        });

        await db.SaveChangesAsync();

        return GroupResult.Ok(notice: T("{0} {1:HH:mm}-{2:HH:mm} added.", Ui.DayName(input.DayOfWeek), input.StartTime, input.EndTime));
    }
}
