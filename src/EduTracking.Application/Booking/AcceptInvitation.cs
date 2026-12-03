using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Booking;

/// <summary>The invited student agrees: their place goes to the teacher (or is confirmed straight away).</summary>
public sealed record AcceptInvitationCommand(Guid StudentId, long RequestId) : ICommand<GroupResult>;

internal sealed class AcceptInvitationCommandHandler(IApplicationDbContext db, ClassGroupSupport groups) : ICommandHandler<AcceptInvitationCommand, GroupResult>
{
    public async Task<GroupResult> Handle(AcceptInvitationCommand query, CancellationToken cancellationToken)
    {
        var studentId = query.StudentId;
        var requestId = query.RequestId;

        var request = await db.BookingRequests
            .Include(r => r.ClassGroup).ThenInclude(g => g.Teacher)
            .FirstOrDefaultAsync(r => r.Id == requestId && r.StudentId == studentId);

        if (request is null || request.Status != BookingRequestStatus.Invited)
        {
            return GroupResult.Fail(T("That invitation is no longer open."));
        }

        var now = DateTime.UtcNow;
        if (!await db.Sessions.AnyAsync(s => s.ClassGroupId == request.ClassGroupId && s.StartUtc > now))
        {
            return GroupResult.Fail(T("That session has already started or was cancelled."));
        }

        request.Status = BookingRequestStatus.Pending;
        request.RequestedAtUtc = now;
        await db.SaveChangesAsync();

        if (!request.ClassGroup.Teacher.AutoApproveBookings)
        {
            return GroupResult.Ok(request.ClassGroupId, T("Accepted. The teacher confirms your place soon."));
        }

        var approved = await groups.ApproveRequestAsync(request.TeacherId, request.Id, request.TeacherId);
        return approved.Succeeded
            ? GroupResult.Ok(request.ClassGroupId, T("Accepted. You are in the session."))
            : GroupResult.Ok(request.ClassGroupId, T("Accepted. The teacher confirms your place soon."));
    }
}
