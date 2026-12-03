using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// Calls a meeting off. The meeting stays on record as cancelled, so its students see
/// what happened, and its time stays blocked on the schedule so nothing else lands there.
/// </summary>
public sealed record CancelMeetingCommand(Guid TeacherId, long SessionId, string? Reason) : ICommand<GroupResult>;

internal sealed class CancelMeetingCommandHandler(IApplicationDbContext db) : ICommandHandler<CancelMeetingCommand, GroupResult>
{
    public async Task<GroupResult> Handle(CancelMeetingCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var sessionId = request.SessionId;
        var reason = request.Reason;

        var text = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (text is null)
        {
            return GroupResult.Fail(T("Tell your students why the meeting is cancelled."));
        }

        if (text.Length > TeacherMeetingSupport.MaxReasonLength)
        {
            return GroupResult.Fail(T("Keep the reason to {0} characters.", TeacherMeetingSupport.MaxReasonLength));
        }

        var session = await db.Sessions
            .Include(s => s.Slot)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.TeacherId == teacherId);

        if (session is null)
        {
            return GroupResult.Fail(T("That meeting no longer exists."));
        }

        if (session.Status != SessionStatus.Scheduled)
        {
            return GroupResult.Fail(T("Only a scheduled meeting can be cancelled."));
        }

        if (session.EndUtc <= DateTime.UtcNow)
        {
            return GroupResult.Fail(T("This meeting has already happened."));
        }

        if (await db.SessionParticipants.AnyAsync(p => p.SessionId == sessionId))
        {
            return GroupResult.Fail(T("Attendance has already been taken for this meeting."));
        }

        session.Status = SessionStatus.CancelledByTeacher;
        session.CancellationReason = text;
        session.Slot.Status = SlotStatus.Unavailable;
        session.Slot.Note = T("Cancelled");

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return GroupResult.Fail(T("Someone changed this meeting while the page was open. Reload and try again."));
        }

        return GroupResult.Ok(session.ClassGroupId, T("Meeting cancelled. Your students will see it on their schedule."));
    }
}
