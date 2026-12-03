using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Booking;

/// <summary>The invited student says no; if nobody is left in the session, the slot is freed.</summary>
public sealed record DeclineInvitationCommand(Guid StudentId, long RequestId) : ICommand<GroupResult>;

internal sealed class DeclineInvitationCommandHandler(IApplicationDbContext db) : ICommandHandler<DeclineInvitationCommand, GroupResult>
{
    public async Task<GroupResult> Handle(DeclineInvitationCommand query, CancellationToken cancellationToken)
    {
        var studentId = query.StudentId;
        var requestId = query.RequestId;

        var request = await db.BookingRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.StudentId == studentId);
        if (request is null || request.Status != BookingRequestStatus.Invited)
        {
            return GroupResult.Fail(T("That invitation is no longer open."));
        }

        request.Status = BookingRequestStatus.WithdrawnByStudent;
        request.DecidedByUserId = studentId;
        request.DecidedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await db.ReleaseIfEmptyAsync(request.ClassGroupId);

        return GroupResult.Ok(request.ClassGroupId, T("Invitation declined."));
    }
}
