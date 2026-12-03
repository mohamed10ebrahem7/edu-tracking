using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Teaching;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

/// <summary>
/// Leaves a class and gives the place back. The membership row is kept (as Left) so the
/// attendance already recorded against past meetings still makes sense.
/// </summary>
public sealed record LeaveClassCommand(Guid StudentId, int GroupId, Guid ActingUserId) : ICommand<GroupResult>;

internal sealed class LeaveClassCommandHandler(IApplicationDbContext db, AccountManager accounts) : ICommandHandler<LeaveClassCommand, GroupResult>
{
    public Task<GroupResult> Handle(LeaveClassCommand request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;
        var groupId = request.GroupId;
        var actingUserId = request.ActingUserId;
        return accounts.InTransactionAsync(async () =>
        {
            var member = await db.ClassGroupMembers
                .FirstOrDefaultAsync(m => m.ClassGroupId == groupId && m.StudentId == studentId);

            if (member is null || member.Status != MemberStatus.Active)
            {
                return GroupResult.Fail(T("You are not in that class."));
            }

            member.Status = MemberStatus.Left;
            member.EndedAtUtc = DateTime.UtcNow;
            member.EndedByUserId = actingUserId;

            await db.SaveChangesAsync();
            await db.ReleasePlaceAsync(groupId);
            await db.ReleaseIfEmptyAsync(groupId);

            return GroupResult.Ok(groupId, T("You have left the class."));
        }, r => r.Succeeded);
    }
}
