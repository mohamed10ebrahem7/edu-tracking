using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

/// <summary>
/// The student's results: graded exams, attendance and the teacher's per-session ratings.
/// Only what the teacher has recorded and published is shown.
/// </summary>
public class StudentReportService(IApplicationDbContext db, StudentPortalService portal)
{
    /// <param name="forParent">
    /// True when a parent is looking: ratings the teacher kept from parents are left out of
    /// the averages. Attendance and released exam results are shown either way.
    /// </param>
    public async Task<StudentReportViewModel?> GetAsync(Guid studentId, bool forParent = false)
    {
        if (await portal.GetHeaderAsync(studentId) is not { } student)
        {
            return null;
        }

        var clock = new WallClock(student.TimeZoneId);
        var results = await LoadResultsAsync(studentId, clock);
        var attendance = await LoadAttendanceAsync(studentId, forParent);
        var upcoming = await LoadUpcomingExamsAsync(studentId, student.GradeLevel, clock);

        var overall = new SubjectAttendanceRow(N("All subjects"),
            attendance.Sum(a => a.Present), attendance.Sum(a => a.Late), attendance.Sum(a => a.Absent),
            attendance.Sum(a => a.Excused), await AverageRatingAsync(studentId, forParent));

        return student.Apply(new StudentReportViewModel
        {
            ZoneName = clock.ZoneName,
            Results = results,
            UpcomingExams = upcoming,
            AttendanceBySubject = attendance,
            Overall = overall,
            Stats = BuildStats(results, overall)
        });
    }

    /// <summary>Headline figures, shared with the dashboard.</summary>
    public async Task<(SubjectAttendanceRow Overall, IReadOnlyList<ExamResultRow> Results)> GetSummaryAsync(
        Guid studentId, string? timeZoneId, bool forParent = false)
    {
        var attendance = await LoadAttendanceAsync(studentId, forParent);
        var overall = new SubjectAttendanceRow(N("All subjects"),
            attendance.Sum(a => a.Present), attendance.Sum(a => a.Late), attendance.Sum(a => a.Absent),
            attendance.Sum(a => a.Excused), await AverageRatingAsync(studentId, forParent));
        return (overall, await LoadResultsAsync(studentId, new WallClock(timeZoneId)));
    }

    public static IReadOnlyList<StatCard> BuildStats(IReadOnlyList<ExamResultRow> results, SubjectAttendanceRow overall)
    {
        var average = results.Count == 0 ? (decimal?)null : Math.Round(results.Average(r => r.Percent), 1);

        return
        [
            new(N("Attendance"), overall.Rate is { } rate ? $"{rate}%" : "—",
                overall.Marked == 0 ? T("No meetings marked yet") : T("{0} meetings marked", overall.Marked), "bi-calendar-check", "green"),
            new(N("Average exam score"), average is { } avg ? $"{avg:0.0}%" : "—",
                results.Count == 0 ? T("No results yet") : results.Count == 1 ? T("1 exam") : T("{0} exams", results.Count), "bi-award", "purple"),
            new(N("Exams passed"), results.Count == 0 ? "—" : $"{results.Count(r => r.Passed)}/{results.Count}", null, "bi-check2-circle", "blue"),
            new(N("Teacher rating"), overall.AverageRating is { } rating ? $"{rating:0.0} / 5" : "—",
                overall.AverageRating is null ? T("No ratings yet") : T("Average across sessions"), "bi-star", "orange")
        ];
    }

    // ---------- loading ----------

    /// <summary>Marked attempts of published exams whose results the teacher has released, newest first.</summary>
    private async Task<List<ExamResultRow>> LoadResultsAsync(Guid studentId, WallClock clock)
    {
        var rows = await db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.StudentId == studentId
                && a.Score != null
                && a.Exam.IsPublished
                && a.Exam.ResultsReleasedAtUtc != null)
            .Select(a => new
            {
                a.Exam.Title,
                Subject = IsArabic ? a.Exam.Subject.NameAr ?? a.Exam.Subject.Name : a.Exam.Subject.Name,
                Teacher = a.Exam.CreatedByTeacher.User.FullName,
                a.Exam.Mode,
                Taken = a.SubmittedAtUtc ?? a.Exam.ScheduledAtUtc ?? a.GradedAtUtc,
                Score = a.Score!.Value,
                a.Exam.TotalMarks,
                a.Exam.PassMarks,
                a.Grade,
                a.TeacherFeedback
            })
            .ToListAsync();

        return [.. rows
            .OrderByDescending(r => r.Taken)
            .Select(r => new ExamResultRow(r.Title, r.Subject, r.Teacher, r.Mode,
                r.Taken is { } taken ? Local(clock, taken) : null,
                r.Score, r.TotalMarks, r.PassMarks, r.Grade, r.TeacherFeedback))];
    }

    private async Task<List<SubjectAttendanceRow>> LoadAttendanceAsync(Guid studentId, bool forParent)
    {
        var marks = await db.SessionParticipants
            .AsNoTracking()
            .Where(p => p.StudentId == studentId
                && p.Status == ParticipantStatus.Confirmed
                && p.Attendance != AttendanceStatus.NotMarked)
            .Select(p => new
            {
                Subject = IsArabic ? p.Session.Subject.NameAr ?? p.Session.Subject.Name : p.Session.Subject.Name,
                p.Attendance,
                PerformanceRating = forParent && !p.IsVisibleToParent ? null : p.PerformanceRating
            })
            .ToListAsync();

        return [.. marks
            .GroupBy(m => m.Subject)
            .OrderBy(g => g.Key)
            .Select(g => new SubjectAttendanceRow(
                g.Key,
                g.Count(m => m.Attendance == AttendanceStatus.Present),
                g.Count(m => m.Attendance == AttendanceStatus.Late),
                g.Count(m => m.Attendance == AttendanceStatus.Absent),
                g.Count(m => m.Attendance == AttendanceStatus.Excused),
                Average(g.Select(m => m.PerformanceRating))))];
    }

    private async Task<decimal?> AverageRatingAsync(Guid studentId, bool forParent)
    {
        var ratings = await db.SessionParticipants
            .AsNoTracking()
            .Where(p => p.StudentId == studentId && p.PerformanceRating != null && (!forParent || p.IsVisibleToParent))
            .Select(p => p.PerformanceRating)
            .ToListAsync();

        return Average(ratings);
    }

    /// <summary>
    /// Published exams still ahead for the student's grade, set by a teacher whose class in
    /// that subject the student is currently in.
    /// </summary>
    private async Task<List<UpcomingExamRow>> LoadUpcomingExamsAsync(Guid studentId, GradeLevel grade, WallClock clock)
    {
        var now = DateTime.UtcNow;

        var rows = await db.Exams
            .AsNoTracking()
            .Where(e => e.IsPublished
                && e.GradeLevel == grade
                && e.ScheduledAtUtc > now
                && !e.Attempts.Any(a => a.StudentId == studentId && a.Score != null)
                && db.ClassGroupMembers.Any(m => m.StudentId == studentId
                    && m.Status == MemberStatus.Active
                    && m.ClassGroup.TeacherId == e.CreatedByTeacherId
                    && m.ClassGroup.SubjectId == e.SubjectId))
            .OrderBy(e => e.ScheduledAtUtc)
            .Select(e => new
            {
                e.Title,
                Subject = IsArabic ? e.Subject.NameAr ?? e.Subject.Name : e.Subject.Name,
                Teacher = e.CreatedByTeacher.User.FullName,
                When = e.ScheduledAtUtc!.Value,
                e.DurationMinutes,
                e.TotalMarks
            })
            .ToListAsync();

        return [.. rows.Select(r => new UpcomingExamRow(r.Title, r.Subject, r.Teacher, Local(clock, r.When), r.DurationMinutes, r.TotalMarks))];
    }

    private static decimal? Average(IEnumerable<byte?> ratings)
    {
        var values = ratings.Where(r => r.HasValue).Select(r => (decimal)r!.Value).ToList();
        return values.Count == 0 ? null : Math.Round(values.Average(), 1);
    }

    private static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
