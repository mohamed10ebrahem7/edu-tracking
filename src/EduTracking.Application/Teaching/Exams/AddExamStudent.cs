using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>Adds one of the teacher's other students who also sat this exam.</summary>
public sealed record AddExamStudentCommand(Guid TeacherId, int ExamId, Guid StudentId) : ICommand<GroupResult>;

internal sealed class AddExamStudentCommandHandler(IApplicationDbContext db, TeacherExamSupport shared) : ICommandHandler<AddExamStudentCommand, GroupResult>
{
    public async Task<GroupResult> Handle(AddExamStudentCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var examId = request.ExamId;
        var studentId = request.StudentId;

        var (exam, error) = await shared.MarkableExamAsync(teacherId, examId);
        if (exam is null)
        {
            return GroupResult.Fail(error!);
        }

        if (!(await shared.AllowedStudentsAsync(teacherId, exam)).Contains(studentId))
        {
            return GroupResult.Fail(T("Only your own students can be added."));
        }

        if (await db.ExamAttempts.AnyAsync(a => a.ExamId == examId && a.StudentId == studentId))
        {
            return GroupResult.Fail(T("That student is already on the sheet."));
        }

        db.ExamAttempts.Add(new ExamAttempt { ExamId = examId, StudentId = studentId, SubmittedAtUtc = exam.ScheduledAtUtc });
        await db.SaveChangesAsync();
        return GroupResult.Ok(examId, T("Student added to the sheet."));
    }
}
