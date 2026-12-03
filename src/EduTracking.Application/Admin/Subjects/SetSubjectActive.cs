using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record SetSubjectActiveCommand(int Id, bool IsActive) : ICommand<SubjectResult>;

internal sealed class SetSubjectActiveCommandHandler(IApplicationDbContext db) : ICommandHandler<SetSubjectActiveCommand, SubjectResult>
{
    public async Task<SubjectResult> Handle(SetSubjectActiveCommand request, CancellationToken cancellationToken)
    {
        var id = request.Id;
        var isActive = request.IsActive;

        var subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == id);
        if (subject is null)
        {
            return SubjectResult.Fail(T("That subject no longer exists."));
        }

        subject.IsActive = isActive;
        await db.SaveChangesAsync();
        return SubjectResult.Ok();
    }
}
