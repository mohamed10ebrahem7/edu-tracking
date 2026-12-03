using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// Closes one meeting: the block turns grey and the class loses that date. Refused once
/// anyone has joined, because a member is owed every meeting they signed up for.
/// </summary>
public sealed record CloseOccurrenceCommand(Guid TeacherId, long SlotId, byte[]? RowVersion) : ICommand<GroupResult>;

internal sealed class CloseOccurrenceCommandHandler(IApplicationDbContext db) : ICommandHandler<CloseOccurrenceCommand, GroupResult>
{
    public async Task<GroupResult> Handle(CloseOccurrenceCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var slotId = request.SlotId;
        var rowVersion = request.RowVersion;

        var slot = await db.TeacherSlots
            .Include(s => s.Session)
            .FirstOrDefaultAsync(s => s.Id == slotId && s.TeacherId == teacherId);

        if (slot is null)
        {
            return GroupResult.Fail(T("That block no longer exists."));
        }

        if (slot.Status == SlotStatus.Unavailable)
        {
            return GroupResult.Fail(T("That block is already closed."));
        }

        var groupId = 0;

        if (slot.Session is { } session)
        {
            groupId = session.ClassGroupId;

            var members = await db.ClassGroups
                .Where(g => g.Id == groupId)
                .Select(g => g.MembersCount)
                .FirstAsync();

            if (members > 0)
            {
                return GroupResult.Fail(T("Students have joined this class, so this meeting cannot be closed."));
            }

            if (await db.SessionParticipants.AnyAsync(p => p.SessionId == session.Id))
            {
                return GroupResult.Fail(T("Attendance has already been recorded for this meeting."));
            }

            db.Sessions.Remove(session);
        }

        slot.Status = SlotStatus.Unavailable;
        slot.Origin = SlotOrigin.Manual;
        slot.ClassGroupScheduleId = null;
        slot.Note = T("Closed by teacher");

        if (rowVersion is { Length: > 0 })
        {
            db.Entry(slot).Property(s => s.RowVersion).OriginalValue = rowVersion;
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return GroupResult.Fail(T("Someone changed this block while the page was open. Reload and try again."));
        }

        return GroupResult.Ok(groupId, T("That meeting is now closed."));
    }
}
