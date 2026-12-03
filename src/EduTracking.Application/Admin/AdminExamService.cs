using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>
/// Management &gt; Exams. Read-only: teachers set and mark their own exams. The admin also
/// sees marks that are not yet released, clearly labelled as hidden from students.
/// </summary>
public class AdminExamService(IApplicationDbContext db, AdminClassService classes)
{
    public async Task<AdminExamsViewModel> ListAsync(Guid adminId, ExamFilter filter, string currentUserName)
    {
        var clock = await classes.AdminClockAsync(adminId);
        var now = DateTime.UtcNow;
        var query = db.Exams.AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(e => e.Title.Contains(term) || e.Subject.Name.Contains(term) || (e.Subject.NameAr != null && e.Subject.NameAr.Contains(term)) || e.CreatedByTeacher.User.SearchName.Contains(SearchText.Normalize(term)));
        }

        if (filter.TeacherId is { } teacher) query = query.Where(e => e.CreatedByTeacherId == teacher);
        if (filter.SubjectId is { } subject) query = query.Where(e => e.SubjectId == subject);

        query = filter.Status switch
        {
            ExamFilter.Upcoming => query.Where(e => e.IsPublished && e.ScheduledAtUtc > now),
            ExamFilter.Draft => query.Where(e => !e.IsPublished),
            ExamFilter.AwaitingRelease => query.Where(e => e.ResultsReleasedAtUtc == null && e.Attempts.Any(a => a.Score != null)),
            ExamFilter.Released => query.Where(e => e.ResultsReleasedAtUtc != null),
            _ => query
        };

        var total = await query.CountAsync();
        var page = Math.Max(1, filter.Page);
        var rows = await Rows(query.OrderByDescending(e => e.ScheduledAtUtc).Skip((page - 1) * filter.PageSize).Take(filter.PageSize), clock);

        var released = await db.Exams.CountAsync(e => e.ResultsReleasedAtUtc != null);
        var awaiting = await db.Exams.CountAsync(e => e.ResultsReleasedAtUtc == null && e.Attempts.Any(a => a.Score != null));
        var upcoming = await db.Exams.CountAsync(e => e.IsPublished && e.ScheduledAtUtc > now);
        var releasedScores = await db.ExamAttempts
            .Where(a => a.Score != null && a.Exam.ResultsReleasedAtUtc != null)
            .Select(a => new { Score = a.Score!.Value, a.Exam.TotalMarks, a.Exam.PassMarks })
            .ToListAsync();
        var passRate = releasedScores.Count == 0 ? (decimal?)null
            : Math.Round(releasedScores.Count(s => s.Score >= s.PassMarks) * 100m / releasedScores.Count, 0);

        return new AdminExamsViewModel
        {
            CurrentUserName = currentUserName,
            ZoneName = clock.ZoneName,
            Exams = rows,
            Filter = filter,
            Page = new PageInfo { Current = page, Size = filter.PageSize, TotalItems = total },
            Subjects = await db.Subjects.OrderBy(s => IsArabic ? s.NameAr ?? s.Name : s.Name).Select(s => new SubjectOption(s.Id, IsArabic ? s.NameAr ?? s.Name : s.Name)).ToListAsync(),
            Teachers = await db.Teachers.OrderBy(t => t.User.FullName).Select(t => new PersonOption(t.UserId, t.User.FullName)).ToListAsync(),
            Stats =
            [
                new(N("Upcoming exams"), upcoming.ToString(), null, "bi-calendar-event", "purple"),
                new(N("Results released"), released.ToString(), null, "bi-award", "blue"),
                new(N("Marks not released"), awaiting.ToString(), awaiting == 0 ? null : T("Teachers to release"), "bi-eye-slash", awaiting == 0 ? "green" : "orange"),
                new(N("Pass rate"), passRate is { } rate ? $"{rate}%" : "—", N("Released results"), "bi-check2-circle", "green")
            ]
        };
    }

    public async Task<AdminExamDetailViewModel?> GetAsync(Guid adminId, int id, string currentUserName)
    {
        var clock = await classes.AdminClockAsync(adminId);
        var row = (await Rows(db.Exams.Where(e => e.Id == id), clock)).FirstOrDefault();
        if (row is null)
        {
            return null;
        }

        var exam = await db.Exams
            .Where(e => e.Id == id)
            .Select(e => new { e.TotalMarks, e.PassMarks, e.DurationMinutes, e.ResultsReleasedAtUtc })
            .SingleAsync();

        var results = await db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == id)
            .OrderBy(a => a.Student.User.FullName)
            .Select(a => new AdminExamResultRow(a.StudentId, a.Student.User.FullName, a.Score, a.Grade, a.TeacherFeedback,
                exam.TotalMarks, exam.PassMarks))
            .ToListAsync();

        return new AdminExamDetailViewModel
        {
            CurrentUserName = currentUserName,
            Exam = row,
            TotalMarks = exam.TotalMarks,
            PassMarks = exam.PassMarks,
            DurationMinutes = exam.DurationMinutes,
            ReleasedLocal = exam.ResultsReleasedAtUtc is { } at ? Local(clock, at) : null,
            Results = results
        };
    }

    private async Task<List<AdminExamRow>> Rows(IQueryable<Exam> exams, WallClock clock)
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

    private static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
