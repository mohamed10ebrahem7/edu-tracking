using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record DeleteSubjectCommand(int Id) : ICommand<SubjectResult>;

internal sealed class DeleteSubjectCommandHandler(IApplicationDbContext db) : ICommandHandler<DeleteSubjectCommand, SubjectResult>
{
    public async Task<SubjectResult> Handle(DeleteSubjectCommand request, CancellationToken cancellationToken)
    {
        var id = request.Id;

        var subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == id);
        if (subject is null)
        {
            return SubjectResult.Fail(T("That subject no longer exists."));
        }

        var inUse = await db.TeacherSubjects.AnyAsync(t => t.SubjectId == id)
            || await db.ClassGroups.AnyAsync(g => g.SubjectId == id)
            || await db.Sessions.AnyAsync(s => s.SubjectId == id)
            || await db.Exams.AnyAsync(e => e.SubjectId == id);
        if (inUse)
        {
            return SubjectResult.Fail(T("This subject is used by teachers, classes or exams, so it cannot be deleted. Deactivate it instead."));
        }

        db.Subjects.Remove(subject);
        await db.SaveChangesAsync();
        return SubjectResult.Ok();
    }
}
