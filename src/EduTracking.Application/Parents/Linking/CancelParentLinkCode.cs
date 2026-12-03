using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Parents;

public sealed record CancelParentLinkCodeCommand(Guid StudentId) : ICommand;

internal sealed class CancelParentLinkCodeCommandHandler(IApplicationDbContext db) : ICommandHandler<CancelParentLinkCodeCommand>
{
    public async Task Handle(CancelParentLinkCodeCommand request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;

        var student = await db.Students.FirstOrDefaultAsync(s => s.UserId == studentId);
        if (student is not null)
        {
            student.ParentLinkCode = null;
            student.ParentLinkCodeExpiresAtUtc = null;
            await db.SaveChangesAsync();
        }
    }
}
