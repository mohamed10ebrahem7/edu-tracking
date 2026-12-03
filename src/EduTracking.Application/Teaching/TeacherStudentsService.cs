using EduTracking.Application.Students;
using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// The teacher's view of their students. A teacher only sees students who have been in one
/// of their classes, and only what happened in their own meetings and exams.
/// </summary>
public class TeacherStudentsService(IApplicationDbContext db)
{
    public const int RecentMeetingCount = 15;

    public async Task<TeacherStudentsViewModel> ListAsync(Guid teacherId, string currentUserName, string? search)
    {
        var members = await db.ClassGroupMembers
            .AsNoTracking()
            .Where(m => m.ClassGroup.TeacherId == teacherId)
            .Select(m => new
            {
                m.StudentId,
                m.Student.User.FullName,
                m.Student.GradeLevel,
                m.Status,
                ClassName = m.ClassGroup.Title ?? (IsArabic ? m.ClassGroup.Subject.NameAr ?? m.ClassGroup.Subject.Name : m.ClassGroup.Subject.Name)
            })
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var folded = SearchText.Normalize(term);
            members = [.. members.Where(m => SearchText.Normalize(m.FullName).Contains(folded, StringComparison.Ordinal))];
        }

        var ids = members.Select(m => m.StudentId).Distinct().ToList();
        var attendance = await AttendanceAsync(teacherId, ids);
        var exams = await ExamMarksAsync(teacherId, ids);

        var rows = members
            .GroupBy(m => m.StudentId)
            .Select(g =>
            {
                var first = g.First();
                var marks = exams.Where(e => e.StudentId == g.Key && e.Score is not null && e.TotalMarks > 0).ToList();
                return new TeacherStudentRow(
                    g.Key,
                    first.FullName,
                    first.GradeLevel,
                    [.. g.Where(m => m.Status == MemberStatus.Active).Select(m => m.ClassName).Distinct().Order()],
                    Summarise(first.FullName, attendance.Where(a => a.StudentId == g.Key)),
                    marks.Count == 0 ? null : Math.Round(marks.Average(m => m.Score!.Value / m.TotalMarks * 100), 1),
                    marks.Count);
            })
            .OrderByDescending(r => r.IsCurrent)
            .ThenBy(r => r.Name)
            .ToList();

        return new TeacherStudentsViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            Search = search,
            Students = rows
        };
    }

    /// <summary>Null when the student has never been in one of this teacher's classes.</summary>
    public async Task<TeacherStudentDetailViewModel?> GetAsync(Guid teacherId, Guid studentId, string currentUserName)
    {
        var classes = await db.ClassGroupMembers
            .AsNoTracking()
            .Where(m => m.ClassGroup.TeacherId == teacherId && m.StudentId == studentId)
            .Select(m => new
            {
                m.ClassGroupId,
                Name = m.ClassGroup.Title ?? (IsArabic ? m.ClassGroup.Subject.NameAr ?? m.ClassGroup.Subject.Name : m.ClassGroup.Subject.Name),
                Subject = IsArabic ? m.ClassGroup.Subject.NameAr ?? m.ClassGroup.Subject.Name : m.ClassGroup.Subject.Name,
                m.Status,
                m.JoinedAtUtc
            })
            .ToListAsync();

        if (classes.Count == 0)
        {
            return null;
        }

        var student = await db.Students
            .AsNoTracking()
            .Where(s => s.UserId == studentId)
            .Select(s => new
            {
                s.User.FullName,
                s.GradeLevel,
                s.School,
                Guardians = s.Parents.OrderBy(p => p.Parent.User.FullName).Select(p => p.Parent.User.FullName).ToList()
            })
            .SingleAsync();

        var clock = await db.TeacherClockAsync(teacherId);
        var attendance = await AttendanceAsync(teacherId, [studentId]);
        var exams = await ExamMarksAsync(teacherId, [studentId]);
        var overall = Summarise(student.FullName, attendance);
        var marked = exams.Where(e => e.Score is not null && e.TotalMarks > 0).ToList();
        var average = marked.Count == 0 ? (decimal?)null : Math.Round(marked.Average(m => m.Score!.Value / m.TotalMarks * 100), 1);

        return new TeacherStudentDetailViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            ZoneName = clock.ZoneName,
            StudentId = studentId,
            Name = student.FullName,
            Grade = student.GradeLevel,
            School = student.School,
            Guardians = student.Guardians,
            Classes = [.. classes
                .OrderBy(c => c.Status != MemberStatus.Active).ThenBy(c => c.Name)
                .Select(c => new StudentClassLine(c.ClassGroupId, c.Name, c.Subject, c.Status, c.JoinedAtUtc,
                    Summarise(c.Name, attendance.Where(a => a.GroupId == c.ClassGroupId))))],
            RecentMeetings = [.. attendance
                .OrderByDescending(a => a.StartUtc)
                .Take(RecentMeetingCount)
                .Select(a =>
                {
                    var (date, start) = clock.ToLocal(a.StartUtc);
                    return new StudentMeetingLine(a.SessionId, a.ClassName, date, start, a.Attendance, a.Rating, a.Comment);
                })],
            Exams = [.. exams
                .OrderByDescending(e => e.ScheduledAtUtc)
                .Select(e => new StudentExamLine(e.ExamId, e.Title, e.ScheduledAtUtc is { } at ? Local(clock, at) : null,
                    e.Score, e.TotalMarks, e.PassMarks, e.Grade, e.Released))],
            Stats =
            [
                new(N("Attendance"), overall.Rate is { } rate ? $"{rate}%" : "—",
                    overall.Marked == 0 ? T("No meetings marked yet") : T("{0} meetings marked", overall.Marked), "bi-calendar-check", "green"),
                new(N("Average rating"), overall.AverageRating is { } r ? $"{r:0.0} / 5" : "—", null, "bi-star", "orange"),
                new(N("Exam average"), average is { } a ? $"{a:0.0}%" : "—",
                    marked.Count == 0 ? T("No marks yet") : (marked.Count == 1 ? T("1 exam") : T("{0} exams", marked.Count)), "bi-award", "purple")
            ]
        };
    }

    // ---------- loading ----------

    private record AttendanceFact(Guid StudentId, long SessionId, int GroupId, string ClassName, DateTime StartUtc,
        AttendanceStatus Attendance, byte? Rating, string? Comment);

    /// <summary>Marked attendance in this teacher's meetings.</summary>
    private async Task<List<AttendanceFact>> AttendanceAsync(Guid teacherId, List<Guid> studentIds) =>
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

    private record ExamFact(Guid StudentId, int ExamId, string Title, DateTime? ScheduledAtUtc, decimal? Score,
        decimal TotalMarks, decimal PassMarks, string? Grade, bool Released);

    /// <summary>Attempts at this teacher's exams, marked or not.</summary>
    private async Task<List<ExamFact>> ExamMarksAsync(Guid teacherId, List<Guid> studentIds) =>
        await db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.Exam.CreatedByTeacherId == teacherId && studentIds.Contains(a.StudentId))
            .Select(a => new ExamFact(a.StudentId, a.ExamId, a.Exam.Title, a.Exam.ScheduledAtUtc, a.Score,
                a.Exam.TotalMarks, a.Exam.PassMarks, a.Grade, a.Exam.ResultsReleasedAtUtc != null))
            .ToListAsync();

    /// <summary>Same rate as the student's own report: late counts as attended, excused is left out.</summary>
    private static SubjectAttendanceRow Summarise(string label, IEnumerable<AttendanceFact> facts)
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

    private static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
