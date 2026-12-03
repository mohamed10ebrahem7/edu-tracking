using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record DeclineJoinRequestCommand(Guid TeacherId, long RequestId, string? Message, Guid ActingUserId) : ICommand<GroupResult>;

internal sealed class DeclineJoinRequestCommandHandler(IApplicationDbContext db) : ICommandHandler<DeclineJoinRequestCommand, GroupResult>
{
    public async Task<GroupResult> Handle(DeclineJoinRequestCommand query, CancellationToken cancellationToken)
    {
        var teacherId = query.TeacherId;
        var requestId = query.RequestId;
        var message = query.Message;
        var actingUserId = query.ActingUserId;

        var request = await db.BookingRequests
            .FirstOrDefaultAsync(r => r.Id == requestId && r.TeacherId == teacherId);

        if (request is null)
        {
            return GroupResult.Fail(T("That request no longer exists."));
        }

        if (request.Status != BookingRequestStatus.Pending)
        {
            return GroupResult.Fail(T("That request has already been decided."));
        }

        request.Status = BookingRequestStatus.Declined;
        request.DeclineMessageToStudent = ClassGroupSupport.Clean(message);
        request.DecidedByUserId = actingUserId;
        request.DecidedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync();
        await db.ReleaseIfEmptyAsync(request.ClassGroupId);

        return GroupResult.Ok(request.ClassGroupId, T("Request declined."));
    }
}
