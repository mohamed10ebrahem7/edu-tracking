using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record RemoveTimeOffCommand(Guid TeacherId, int Id) : ICommand<GroupResult>;

internal sealed class RemoveTimeOffCommandHandler(IApplicationDbContext db) : ICommandHandler<RemoveTimeOffCommand, GroupResult>
{
    public async Task<GroupResult> Handle(RemoveTimeOffCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var id = request.Id;

        var off = await db.TeacherTimeOffs.FirstOrDefaultAsync(o => o.Id == id && o.TeacherId == teacherId);
        if (off is null)
        {
            return GroupResult.Fail(T("That time off no longer exists."));
        }

        db.TeacherTimeOffs.Remove(off);
        await db.SaveChangesAsync();

        return GroupResult.Ok(notice: T("Time off removed."));
    }
}
