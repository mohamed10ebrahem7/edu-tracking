using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record RemoveMemberCommand(Guid TeacherId, int GroupId, Guid StudentId, Guid ActingUserId) : ICommand<GroupResult>;

internal sealed class RemoveMemberCommandHandler(IApplicationDbContext db, AccountManager accounts) : ICommandHandler<RemoveMemberCommand, GroupResult>
{
    public Task<GroupResult> Handle(RemoveMemberCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var groupId = request.GroupId;
        var studentId = request.StudentId;
        var actingUserId = request.ActingUserId;
        return accounts.InTransactionAsync(async () =>
        {
            var member = await db.ClassGroupMembers
                .FirstOrDefaultAsync(m => m.ClassGroupId == groupId
                    && m.StudentId == studentId
                    && m.ClassGroup.TeacherId == teacherId);

            if (member is null)
            {
                return GroupResult.Fail(T("That student is not in this class."));
            }

            if (member.Status != MemberStatus.Active)
            {
                return GroupResult.Fail(T("That student has already left this class."));
            }

            member.Status = MemberStatus.Removed;
            member.EndedAtUtc = DateTime.UtcNow;
            member.EndedByUserId = actingUserId;

            await db.SaveChangesAsync();
            await db.ReleasePlaceAsync(groupId);
            await db.ReleaseIfEmptyAsync(groupId);

            return GroupResult.Ok(groupId, T("Student removed from the class."));
        }, r => r.Succeeded);
    }
}
