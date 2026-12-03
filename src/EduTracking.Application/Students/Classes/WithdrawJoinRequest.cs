using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

/// <summary>Takes back a request the teacher has not answered yet.</summary>
public sealed record WithdrawJoinRequestCommand(Guid StudentId, long RequestId, Guid ActingUserId) : ICommand<GroupResult>;

internal sealed class WithdrawJoinRequestCommandHandler(IApplicationDbContext db) : ICommandHandler<WithdrawJoinRequestCommand, GroupResult>
{
    public async Task<GroupResult> Handle(WithdrawJoinRequestCommand query, CancellationToken cancellationToken)
    {
        var studentId = query.StudentId;
        var requestId = query.RequestId;
        var actingUserId = query.ActingUserId;

        var request = await db.BookingRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.StudentId == studentId);
        if (request is null)
        {
            return GroupResult.Fail(T("That request no longer exists."));
        }

        if (request.Status != BookingRequestStatus.Pending)
        {
            return GroupResult.Fail(T("The teacher has already answered that request."));
        }

        request.Status = BookingRequestStatus.WithdrawnByStudent;
        request.DecidedByUserId = actingUserId;
        request.DecidedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await db.ReleaseIfEmptyAsync(request.ClassGroupId);

        return GroupResult.Ok(request.ClassGroupId, T("Request withdrawn."));
    }
}
