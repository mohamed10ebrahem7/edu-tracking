using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>
/// Management &gt; Exams. Read-only: teachers set and mark their own exams. The admin also
/// sees marks that are not yet released, clearly labelled as hidden from students.
/// </summary>
public sealed class AdminExamSupport(IApplicationDbContext db)
{
    internal async Task<List<AdminExamRow>> Rows(IQueryable<Exam> exams, WallClock clock)
    {
        var rows = await exams
            .AsNoTracking()
            .Select(e => new
            {
                e.Id, e.Title, Subject = IsArabic ? e.Subject.NameAr ?? e.Subject.Name : e.Subject.Name, e.GradeLevel, e.CreatedByTeacherId, Teacher = e.CreatedByTeacher.User.FullName,
                e.ScheduledAtUtc, e.IsPublished, Released = e.ResultsReleasedAtUtc != null, e.TotalMarks, e.PassMarks,
                Scores = e.Attempts.Where(a => a.Score != null).Select(a => a.Score!.Value).ToList(),
                Expected = db.ClassGroupMembers
                    .Where(m => m.Status == MemberStatus.Active
                        && m.ClassGroup.TeacherId == e.CreatedByTeacherId
                        && m.ClassGroup.SubjectId == e.SubjectId
                        && m.ClassGroup.GradeLevel == e.GradeLevel)
                    .Select(m => m.StudentId)
                    .Distinct()
                    .Count()
            })
            .ToListAsync();

        return [.. rows.Select(e => new AdminExamRow(e.Id, e.Title, e.Subject, e.GradeLevel, e.CreatedByTeacherId, e.Teacher,
            e.ScheduledAtUtc is { } at ? Local(clock, at) : null, e.IsPublished, e.Released,
            Math.Max(e.Expected, e.Scores.Count), ExamStatistics.From(e.Scores, e.TotalMarks, e.PassMarks)))];
    }

    internal static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
