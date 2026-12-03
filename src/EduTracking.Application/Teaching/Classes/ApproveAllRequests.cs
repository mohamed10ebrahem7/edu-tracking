using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// Approves every waiting request of one class, oldest first, until it is full. Each
/// approval claims its own place, so a full class stops the run with what was approved.
/// </summary>
public sealed record ApproveAllRequestsCommand(Guid TeacherId, int GroupId, Guid ActingUserId) : ICommand<GroupResult>;

internal sealed class ApproveAllRequestsCommandHandler(IApplicationDbContext db, ClassGroupSupport shared) : ICommandHandler<ApproveAllRequestsCommand, GroupResult>
{
    public async Task<GroupResult> Handle(ApproveAllRequestsCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var groupId = request.GroupId;
        var actingUserId = request.ActingUserId;

        var pending = await db.BookingRequests
            .Where(r => r.ClassGroupId == groupId && r.TeacherId == teacherId && r.Status == BookingRequestStatus.Pending)
            .OrderBy(r => r.RequestedAtUtc)
            .Select(r => r.Id)
            .ToListAsync();

        if (pending.Count == 0)
        {
            return GroupResult.Fail(T("Nobody is waiting to join this class."));
        }

        var approved = 0;
        foreach (var id in pending)
        {
            var result = await shared.ApproveRequestAsync(teacherId, id, actingUserId);
            if (!result.Succeeded)
            {
                return approved == 0
                    ? result
                    : GroupResult.Ok(groupId, T("Approved {0} of {1}; the class is full now.", approved, pending.Count));
            }

            approved++;
        }

        return GroupResult.Ok(groupId, approved == 1 ? T("Request approved.") : T("All {0} requests approved.", approved));
    }
}
