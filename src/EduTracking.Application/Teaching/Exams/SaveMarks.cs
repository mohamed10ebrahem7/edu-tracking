using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// Saves scores, letter grades and feedback. An empty score leaves the student unmarked.
/// Marks can be corrected after release; students then see the corrected mark.
/// </summary>
public sealed record SaveMarksCommand(Guid TeacherId, int ExamId, IReadOnlyList<MarkInput> Rows) : ICommand<GroupResult>;

internal sealed class SaveMarksCommandHandler(IApplicationDbContext db, TeacherExamSupport shared) : ICommandHandler<SaveMarksCommand, GroupResult>
{
    public async Task<GroupResult> Handle(SaveMarksCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var examId = request.ExamId;
        var rows = request.Rows;

        var (exam, error) = await shared.MarkableExamAsync(teacherId, examId);
        if (exam is null)
        {
            return GroupResult.Fail(error!);
        }

        var allowed = await shared.AllowedStudentsAsync(teacherId, exam);

        foreach (var row in rows)
        {
            if (!allowed.Contains(row.StudentId))
            {
                return GroupResult.Fail(T("One of the students is not one of yours."));
            }

            if (row.Score is { } score && (score < 0 || score > exam.TotalMarks))
            {
                return GroupResult.Fail(T("Scores must be between 0 and {0:0.##}.", exam.TotalMarks));
            }

            if (row.LetterGrade?.Trim().Length > TeacherExamSupport.MaxGradeLength)
            {
                return GroupResult.Fail(T("Keep letter grades to {0} characters.", TeacherExamSupport.MaxGradeLength));
            }

            if (row.Feedback?.Trim().Length > TeacherExamSupport.MaxFeedbackLength)
            {
                return GroupResult.Fail(T("Keep feedback to {0} characters.", TeacherExamSupport.MaxFeedbackLength));
            }
        }

        var attempts = await db.ExamAttempts.Where(a => a.ExamId == examId).ToDictionaryAsync(a => a.StudentId);
        var now = DateTime.UtcNow;

        foreach (var row in rows.DistinctBy(r => r.StudentId))
        {
            var grade = string.IsNullOrWhiteSpace(row.LetterGrade) ? null : row.LetterGrade.Trim().ToUpperInvariant();
            var feedback = string.IsNullOrWhiteSpace(row.Feedback) ? null : row.Feedback.Trim();

            if (!attempts.TryGetValue(row.StudentId, out var attempt))
            {
                if (row.Score is null && grade is null && feedback is null)
                {
                    continue;
                }

                attempt = new ExamAttempt { ExamId = examId, StudentId = row.StudentId, SubmittedAtUtc = exam.ScheduledAtUtc ?? now };
                db.ExamAttempts.Add(attempt);
                attempts[row.StudentId] = attempt;
            }

            attempt.Score = row.Score is { } s ? decimal.Round(s, 2) : null;
            attempt.Grade = grade;
            attempt.TeacherFeedback = feedback;
            attempt.GradedByUserId = row.Score is null ? null : teacherId;
            attempt.GradedAtUtc = row.Score is null ? null : now;
        }

        await db.SaveChangesAsync();

        var marked = attempts.Values.Count(a => a.Score is not null);
        return GroupResult.Ok(examId, exam.ResultsReleasedAtUtc is null
            ? T("Marks saved ({0} marked). Students see them once you release the results.", marked)
            : T("Marks saved ({0} marked). Students see the changes straight away.", marked));
    }
}
