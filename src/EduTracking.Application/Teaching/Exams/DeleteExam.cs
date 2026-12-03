using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record DeleteExamCommand(Guid TeacherId, int Id) : ICommand<GroupResult>;

internal sealed class DeleteExamCommandHandler(IApplicationDbContext db) : ICommandHandler<DeleteExamCommand, GroupResult>
{
    public async Task<GroupResult> Handle(DeleteExamCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var id = request.Id;

        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == id && e.CreatedByTeacherId == teacherId);
        if (exam is null)
        {
            return GroupResult.Fail(T("That exam no longer exists."));
        }

        if (await db.ExamAttempts.AnyAsync(a => a.ExamId == id && a.Score != null))
        {
            return GroupResult.Fail(T("Marks have been entered for this exam, so it cannot be deleted."));
        }

        db.Exams.Remove(exam);
        await db.SaveChangesAsync();
        return GroupResult.Ok(0, T("Exam deleted."));
    }
}
