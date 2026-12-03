using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>Shows the marks to students, or hides them again.</summary>
public sealed record SetResultsReleasedCommand(Guid TeacherId, int ExamId, bool Released) : ICommand<GroupResult>;

internal sealed class SetResultsReleasedCommandHandler(IApplicationDbContext db, TeacherExamSupport shared) : ICommandHandler<SetResultsReleasedCommand, GroupResult>
{
    public async Task<GroupResult> Handle(SetResultsReleasedCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var examId = request.ExamId;
        var released = request.Released;

        var (exam, error) = await shared.MarkableExamAsync(teacherId, examId);
        if (exam is null)
        {
            return GroupResult.Fail(error!);
        }

        if (released)
        {
            if (!await db.ExamAttempts.AnyAsync(a => a.ExamId == examId && a.Score != null))
            {
                return GroupResult.Fail(T("Enter at least one mark before releasing the results."));
            }

            exam.ResultsReleasedAtUtc ??= DateTime.UtcNow;
        }
        else
        {
            exam.ResultsReleasedAtUtc = null;
        }

        await db.SaveChangesAsync();
        return GroupResult.Ok(examId, released
            ? T("Results released. Students can see their marks under Reports & Marks.")
            : T("Results hidden from students again."));
    }
}
