using EduTracking.Application.Students;
using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// The teacher's view of their students. A teacher only sees students who have been in one
/// of their classes, and only what happened in their own meetings and exams.
/// </summary>
public sealed class TeacherStudentsSupport(IApplicationDbContext db)
{
    public const int RecentMeetingCount = 15;

    // ---------- loading ----------

    internal record AttendanceFact(Guid StudentId, long SessionId, int GroupId, string ClassName, DateTime StartUtc,
        AttendanceStatus Attendance, byte? Rating, string? Comment);

    /// <summary>Marked attendance in this teacher's meetings.</summary>
    internal async Task<List<AttendanceFact>> AttendanceAsync(Guid teacherId, List<Guid> studentIds) =>
        await db.SessionParticipants
            .AsNoTracking()
            .Where(p => p.Session.TeacherId == teacherId
                && studentIds.Contains(p.StudentId)
                && p.Status == ParticipantStatus.Confirmed
                && p.Attendance != AttendanceStatus.NotMarked)
            .Select(p => new AttendanceFact(p.StudentId, p.SessionId, p.Session.ClassGroupId,
                p.Session.ClassGroup.Title ?? (IsArabic ? p.Session.Subject.NameAr ?? p.Session.Subject.Name : p.Session.Subject.Name), p.Session.StartUtc, p.Attendance,
                p.PerformanceRating, p.TeacherComment))
            .ToListAsync();

    internal record ExamFact(Guid StudentId, int ExamId, string Title, DateTime? ScheduledAtUtc, decimal? Score,
        decimal TotalMarks, decimal PassMarks, string? Grade, bool Released);

    /// <summary>Attempts at this teacher's exams, marked or not.</summary>
    internal async Task<List<ExamFact>> ExamMarksAsync(Guid teacherId, List<Guid> studentIds) =>
        await db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.Exam.CreatedByTeacherId == teacherId && studentIds.Contains(a.StudentId))
            .Select(a => new ExamFact(a.StudentId, a.ExamId, a.Exam.Title, a.Exam.ScheduledAtUtc, a.Score,
                a.Exam.TotalMarks, a.Exam.PassMarks, a.Grade, a.Exam.ResultsReleasedAtUtc != null))
            .ToListAsync();

    /// <summary>Same rate as the student's own report: late counts as attended, excused is left out.</summary>
    internal static SubjectAttendanceRow Summarise(string label, IEnumerable<AttendanceFact> facts)
    {
        var list = facts.ToList();
        var ratings = list.Where(f => f.Rating is not null).Select(f => (decimal)f.Rating!.Value).ToList();
        return new SubjectAttendanceRow(label,
            list.Count(f => f.Attendance == AttendanceStatus.Present),
            list.Count(f => f.Attendance == AttendanceStatus.Late),
            list.Count(f => f.Attendance == AttendanceStatus.Absent),
            list.Count(f => f.Attendance == AttendanceStatus.Excused),
            ratings.Count == 0 ? null : Math.Round(ratings.Average(), 1));
    }

    internal static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
