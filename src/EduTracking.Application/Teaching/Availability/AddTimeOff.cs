using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record AddTimeOffCommand(Guid TeacherId, TimeOffInput Input) : ICommand<GroupResult>;

internal sealed class AddTimeOffCommandHandler(IApplicationDbContext db, TeacherAvailabilitySupport shared) : ICommandHandler<AddTimeOffCommand, GroupResult>
{
    public async Task<GroupResult> Handle(AddTimeOffCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var input = request.Input;

        if (input.To < input.From)
        {
            return GroupResult.Fail(T("The last day off cannot be before the first."));
        }

        var clock = await shared.ClockAsync(teacherId);

        if (input.To < clock.Today())
        {
            return GroupResult.Fail(T("Those dates have already passed. Time off only affects classes created from now on."));
        }

        var startUtc = clock.StartOfDayUtc(input.From);
        var endUtc = clock.StartOfDayUtc(input.To.AddDays(1));

        var booked = await db.TeacherSlots
            .Where(s => s.TeacherId == teacherId && s.StartUtc < endUtc && s.EndUtc > startUtc)
            .Where(s => s.Session != null && s.Session.ClassGroup.MembersCount > 0)
            .CountAsync();

        if (booked > 0)
        {
            return GroupResult.Fail(T("{0} meetings in that range already have students. Cancel them first.", booked));
        }

        db.TeacherTimeOffs.Add(new TeacherTimeOff
        {
            TeacherId = teacherId,
            StartUtc = startUtc,
            EndUtc = endUtc,
            Reason = string.IsNullOrWhiteSpace(input.Reason) ? null : input.Reason.Trim()
        });

        await db.SaveChangesAsync();

        return GroupResult.Ok(notice: T("Time off added. Existing meetings in that range stay put until you cancel them."));
    }
}
