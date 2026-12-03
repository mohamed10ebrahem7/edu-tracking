using EduTracking.Application.Common.Messaging;
using EduTracking.Application.Students;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetAdminReportQuery(Guid AdminId, string CurrentUserName, DateOnly? From, DateOnly? To) : IQuery<AdminReportViewModel>;

internal sealed class GetAdminReportQueryHandler(IApplicationDbContext db, AdminLookups classes) : IQueryHandler<GetAdminReportQuery, AdminReportViewModel>
{
    public async Task<AdminReportViewModel> Handle(GetAdminReportQuery request, CancellationToken cancellationToken)
    {
        var adminId = request.AdminId;
        var currentUserName = request.CurrentUserName;
        var from = request.From;
        var to = request.To;

        var clock = await classes.AdminClockAsync(adminId);
        var today = clock.Today();
        string? notice = null;

        var end = to ?? today;
        var start = from ?? end.AddDays(-(AdminReportViewModel.DefaultDays - 1));
        if (start > end)
        {
            (start, end) = (end, start);
            notice = "The dates were the wrong way round, so they have been swapped.";
        }

        if (end.DayNumber - start.DayNumber + 1 > AdminReportViewModel.MaxDays)
        {
            start = end.AddDays(-(AdminReportViewModel.MaxDays - 1));
            notice = T("Reports cover at most {0} days, so the start date was moved.", AdminReportViewModel.MaxDays);
        }

        var fromUtc = clock.StartOfDayUtc(start);
        var toUtc = clock.StartOfDayUtc(end.AddDays(1));
        var now = DateTime.UtcNow;

        // ---------- attendance ----------

        var marks = await db.SessionParticipants
            .AsNoTracking()
            .Where(p => p.Session.StartUtc >= fromUtc && p.Session.StartUtc < toUtc
                && p.Status == ParticipantStatus.Confirmed
                && p.Attendance != AttendanceStatus.NotMarked)
            .Select(p => new
            {
                p.StudentId,
                p.Attendance,
                p.PerformanceRating,
                Subject = IsArabic ? p.Session.Subject.NameAr ?? p.Session.Subject.Name : p.Session.Subject.Name,
                p.Session.ClassGroup.GradeLevel,
                p.Session.TeacherId,
                Teacher = p.Session.Teacher.User.FullName
            })
            .ToListAsync();

        SubjectAttendanceRow Row<T>(string label, IEnumerable<T> items, Func<T, AttendanceStatus> status, Func<T, byte?> rating)
        {
            var list = items.ToList();
            var ratings = list.Select(rating).Where(r => r is not null).Select(r => (decimal)r!.Value).ToList();
            return new SubjectAttendanceRow(label,
                list.Count(i => status(i) == AttendanceStatus.Present),
                list.Count(i => status(i) == AttendanceStatus.Late),
                list.Count(i => status(i) == AttendanceStatus.Absent),
                list.Count(i => status(i) == AttendanceStatus.Excused),
                ratings.Count == 0 ? null : Math.Round(ratings.Average(), 1));
        }

        var overall = Row("All", marks, m => m.Attendance, m => m.PerformanceRating);

        // ---------- meetings held and written up ----------

        var meetings = await db.Sessions
            .AsNoTracking()
            .Where(s => s.StartUtc >= fromUtc && s.StartUtc < toUtc)
            .Select(s => new
            {
                s.TeacherId,
                Teacher = s.Teacher.User.FullName,
                s.Status,
                Ended = s.EndUtc <= now,
                HasStudents = s.Participants.Any() || s.ClassGroup.Members.Any(m => m.JoinedAtUtc <= s.EndUtc
                    && (m.Status == MemberStatus.Active || (m.EndedAtUtc != null && s.StartUtc < m.EndedAtUtc))),
                HasReport = s.Report != null
            })
            .ToListAsync();

        var held = meetings.Where(m => m.Ended && m.HasStudents
            && m.Status != SessionStatus.Cancelled && m.Status != SessionStatus.CancelledByTeacher).ToList();
        var cancelled = meetings.Count(m => m.Status is SessionStatus.Cancelled or SessionStatus.CancelledByTeacher);

        var teachers = held.Select(m => (m.TeacherId, m.Teacher))
            .Concat(marks.Select(m => (m.TeacherId, m.Teacher)))
            .Distinct()
            .OrderBy(t => t.Teacher)
            .Select(t => new TeacherReportRow(
                t.TeacherId,
                Row(t.Teacher, marks.Where(m => m.TeacherId == t.TeacherId), m => m.Attendance, m => m.PerformanceRating),
                held.Count(m => m.TeacherId == t.TeacherId),
                held.Count(m => m.TeacherId == t.TeacherId && m.Status == SessionStatus.Completed && m.HasReport)))
            .ToList();

        // ---------- exams (released results only) ----------

        var exams = await db.Exams
            .AsNoTracking()
            .Where(e => e.IsPublished && e.ScheduledAtUtc >= fromUtc && e.ScheduledAtUtc < toUtc)
            .Select(e => new
            {
                Subject = IsArabic ? e.Subject.NameAr ?? e.Subject.Name : e.Subject.Name,
                e.TotalMarks,
                e.PassMarks,
                Released = e.ResultsReleasedAtUtc != null,
                Scores = e.Attempts.Where(a => a.Score != null).Select(a => a.Score!.Value).ToList()
            })
            .ToListAsync();

        var examRows = exams
            .GroupBy(e => e.Subject)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var scored = g.Where(e => e.Released)
                    .SelectMany(e => e.Scores.Select(s => (Percent: e.TotalMarks > 0 ? s / e.TotalMarks * 100 : 0, Passed: s >= e.PassMarks)))
                    .ToList();
                return new ExamSubjectRow(g.Key, g.Count(), scored.Count,
                    scored.Count == 0 ? null : Math.Round(scored.Average(s => s.Percent), 1),
                    scored.Count == 0 ? null : Math.Round(scored.Count(s => s.Passed) * 100m / scored.Count, 0));
            })
            .ToList();

        var allScores = examRows.Sum(r => r.Marked);
        var examAverage = allScores == 0 ? (decimal?)null
            : Math.Round(examRows.Where(r => r.AveragePercent is not null).Sum(r => r.AveragePercent!.Value * r.Marked) / allScores, 1);

        // ---------- class fill (running classes) ----------

        var fill = await db.ClassGroups
            .AsNoTracking()
            .Where(g => g.EndDate >= today)
            .Select(g => new ClassFillRow(g.Id, g.Title ?? (IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name), g.Teacher.User.FullName, g.MembersCount, g.MaxStudents,
                g.JoinRequests.Count(r => r.Status == BookingRequestStatus.Pending)))
            .ToListAsync();

        return new AdminReportViewModel
        {
            CurrentUserName = currentUserName,
            ZoneName = clock.ZoneName,
            From = start,
            To = end,
            Notice = notice,
            BySubject = [.. marks.GroupBy(m => m.Subject).OrderBy(g => g.Key).Select(g => Row(g.Key, g, m => m.Attendance, m => m.PerformanceRating))],
            ByGrade = [.. marks.GroupBy(m => m.GradeLevel).OrderBy(g => g.Key).Select(g => Row(Ui.GradeLabel(g.Key), g, m => m.Attendance, m => m.PerformanceRating))],
            ByTeacher = teachers,
            Exams = examRows,
            ClassFill = [.. fill.OrderByDescending(f => f.FillPercent).ThenBy(f => f.Name)],
            Stats =
            [
                new(N("Attendance"), overall.Rate is { } rate ? $"{rate}%" : "—", T("{0} marks", overall.Marked), "bi-calendar-check", "green"),
                new(N("Meetings held"), held.Count.ToString(), cancelled == 0 ? null : T("{0} cancelled", cancelled), "bi-calendar-week", "purple"),
                new(N("Written up"), held.Count == 0 ? "—" : $"{Math.Round(held.Count(m => m.Status == SessionStatus.Completed && m.HasReport) * 100m / held.Count, 0)}%",
                    "Attendance and report", "bi-clipboard-check", "blue"),
                new(N("Exam average"), examAverage is { } avg ? $"{avg:0.0}%" : "—", allScores == 0 ? T("No released results") : T("{0} released marks", allScores), "bi-award", "orange"),
                new(N("Active students"), marks.Where(m => m.Attendance is AttendanceStatus.Present or AttendanceStatus.Late)
                    .Select(m => m.StudentId).Distinct().Count().ToString(), N("Attended at least once"), "bi-mortarboard", "indigo")
            ]
        };
    }
}
