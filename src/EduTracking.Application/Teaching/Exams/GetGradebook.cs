using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record GetGradebookQuery(Guid TeacherId, int ExamId, string CurrentUserName) : IQuery<GradebookViewModel?>;

internal sealed class GetGradebookQueryHandler(IApplicationDbContext db, TeacherExamSupport shared) : IQueryHandler<GetGradebookQuery, GradebookViewModel?>
{
    public async Task<GradebookViewModel?> Handle(GetGradebookQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var examId = request.ExamId;
        var currentUserName = request.CurrentUserName;

        var exam = await db.Exams
            .AsNoTracking()
            .Where(e => e.Id == examId && e.CreatedByTeacherId == teacherId)
            .Select(e => new
            {
                e.Id, e.Title, Subject = IsArabic ? e.Subject.NameAr ?? e.Subject.Name : e.Subject.Name, e.SubjectId, e.GradeLevel, e.ScheduledAtUtc,
                e.TotalMarks, e.PassMarks, e.IsPublished, e.ResultsReleasedAtUtc
            })
            .FirstOrDefaultAsync();

        if (exam is null)
        {
            return null;
        }

        var clock = await db.TeacherClockAsync(teacherId);
        var expected = await shared.ExpectedStudents(teacherId, exam.SubjectId, exam.GradeLevel)
            .Select(s => new { s.UserId, s.User.FullName, s.GradeLevel })
            .ToListAsync();

        var attempts = await db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == examId)
            .Select(a => new { a.StudentId, a.Student.User.FullName, a.Student.GradeLevel, a.Score, a.Grade, a.TeacherFeedback })
            .ToListAsync();

        var rows = expected
            .Select(s => (s.UserId, s.FullName, s.GradeLevel))
            .Concat(attempts.Where(a => expected.All(e => e.UserId != a.StudentId)).Select(a => (UserId: a.StudentId, a.FullName, a.GradeLevel)))
            .Select(s =>
            {
                var attempt = attempts.FirstOrDefault(a => a.StudentId == s.UserId);
                return new GradebookRow(s.UserId, s.FullName, s.GradeLevel, expected.Any(e => e.UserId == s.UserId),
                    attempt?.Score, attempt?.Grade, attempt?.TeacherFeedback);
            })
            .OrderBy(r => r.Name)
            .ToList();

        var others = await db.ClassGroupMembers
            .AsNoTracking()
            .Where(m => m.ClassGroup.TeacherId == teacherId && m.Status == MemberStatus.Active)
            .Select(m => new { m.StudentId, m.Student.User.FullName })
            .Distinct()
            .ToListAsync();

        return new GradebookViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            ExamId = exam.Id,
            Title = exam.Title,
            Subject = exam.Subject,
            GradeLevel = exam.GradeLevel,
            WhenLocal = exam.ScheduledAtUtc is { } at ? TeacherExamSupport.Local(clock, at) : null,
            TotalMarks = exam.TotalMarks,
            PassMarks = exam.PassMarks,
            IsPublished = exam.IsPublished,
            HasStarted = exam.ScheduledAtUtc is null || exam.ScheduledAtUtc <= DateTime.UtcNow,
            ResultsReleasedLocal = exam.ResultsReleasedAtUtc is { } released ? TeacherExamSupport.Local(clock, released) : null,
            Rows = rows,
            OtherStudents = [.. others
                .Where(o => rows.All(r => r.StudentId != o.StudentId))
                .OrderBy(o => o.FullName)
                .Select(o => new StudentChoice(o.StudentId, o.FullName))]
        };
    }
}
