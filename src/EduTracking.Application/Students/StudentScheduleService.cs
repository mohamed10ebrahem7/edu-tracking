using System.Linq.Expressions;
using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

/// <summary>
/// The student's meetings. A meeting is theirs when it falls inside a period they were a
/// member of its class, or when the teacher recorded attendance for them. Times are converted
/// to the student's own time zone, which may differ from the teacher's.
/// </summary>
public class StudentScheduleService(IApplicationDbContext db, StudentPortalService portal)
{
    public async Task<StudentWeekViewModel?> GetWeekAsync(Guid studentId, DateOnly? requestedWeek)
    {
        if (await portal.GetHeaderAsync(studentId) is not { } student)
        {
            return null;
        }

        var clock = new WallClock(student.TimeZoneId);
        var today = clock.Today();
        var weekStart = Monday(requestedWeek ?? today);
        var fromUtc = clock.StartOfDayUtc(weekStart);
        var toUtc = clock.StartOfDayUtc(weekStart.AddDays(7));

        var meetings = await LoadAsync(studentId, clock,
            db.Sessions.Where(s => s.StartUtc >= fromUtc && s.StartUtc < toUtc), newestFirst: false, take: null);

        var days = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var date = weekStart.AddDays(offset);
                return new StudentScheduleDay(date, date == today,
                    [.. meetings.Select(m => m.Meeting).Where(m => m.Date == date).OrderBy(m => m.Start)]);
            })
            .ToList();

        return student.Apply(new StudentWeekViewModel
        {
            ZoneName = clock.ZoneName,
            WeekStart = weekStart,
            WeekEnd = weekStart.AddDays(6),
            PreviousWeekStart = weekStart.AddDays(-7),
            NextWeekStart = weekStart.AddDays(7),
            ThisWeekStart = Monday(today),
            IsCurrentWeek = weekStart == Monday(today),
            Days = days
        });
    }

    /// <param name="forParent">
    /// True when a parent is looking: the teacher's rating and comment are left out where the
    /// teacher chose that parents should not see them. Attendance is always shown.
    /// </param>
    public async Task<StudentHistoryViewModel?> GetHistoryAsync(Guid studentId, int page, bool forParent = false)
    {
        if (await portal.GetHeaderAsync(studentId) is not { } student)
        {
            return null;
        }

        page = Math.Max(1, page);
        var clock = new WallClock(student.TimeZoneId);
        var now = DateTime.UtcNow;

        var entries = await LoadAsync(studentId, clock,
            db.Sessions.Where(s => s.StartUtc < now), newestFirst: true,
            take: StudentHistoryViewModel.PageSize + 1, skip: (page - 1) * StudentHistoryViewModel.PageSize, forParent: forParent);

        return student.Apply(new StudentHistoryViewModel
        {
            ZoneName = clock.ZoneName,
            Page = page,
            HasMore = entries.Count > StudentHistoryViewModel.PageSize,
            Entries = [.. entries.Take(StudentHistoryViewModel.PageSize)]
        });
    }

    /// <summary>The next meetings, soonest first; used by the dashboard.</summary>
    public async Task<IReadOnlyList<StudentMeeting>> GetUpcomingAsync(Guid studentId, string? timeZoneId, int count)
    {
        var now = DateTime.UtcNow;
        var entries = await LoadAsync(studentId, new WallClock(timeZoneId),
            db.Sessions.Where(s => s.StartUtc >= now && s.Status == SessionStatus.Scheduled), newestFirst: false, take: count);
        return [.. entries.Select(e => e.Meeting)];
    }

    // ---------- loading ----------

    /// <summary>
    /// The student's meetings within <paramref name="window"/>. Membership is checked per
    /// meeting: joined before it ended, and still a member, or left only after it started.
    /// </summary>
    private async Task<List<StudentHistoryEntry>> LoadAsync(Guid studentId, WallClock clock,
        IQueryable<Session> window, bool newestFirst, int? take, int skip = 0, bool forParent = false)
    {
        var now = DateTime.UtcNow;

        var query = window.Where(BelongsTo(studentId));
        query = newestFirst
            ? query.OrderByDescending(s => s.StartUtc)
            : query.OrderBy(s => s.StartUtc);

        if (skip > 0)
        {
            query = query.Skip(skip);
        }

        if (take is { } limit)
        {
            query = query.Take(limit);
        }

        var rows = await query
            .AsNoTracking()
            .Select(s => new
            {
                s.Id,
                s.ClassGroupId,
                s.StartUtc,
                s.EndUtc,
                s.Title,
                GroupTitle = s.ClassGroup.Title,
                Subject = IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name,
                Teacher = s.Teacher.User.FullName,
                s.Kind,
                s.Status,
                s.CancellationReason,
                s.MeetingUrl,
                Participant = s.Participants
                    .Where(p => p.StudentId == studentId)
                    .Select(p => new { p.Attendance, p.MinutesAttended, p.PerformanceRating, p.TeacherComment, p.IsVisibleToParent })
                    .FirstOrDefault(),
                Topics = s.Report != null ? s.Report.TopicsCovered : null,
                Homework = s.Report != null ? s.Report.Homework : null
            })
            .ToListAsync();

        return [.. rows.Select(r =>
        {
            var (date, start) = clock.ToLocal(r.StartUtc);
            var (_, end) = clock.ToLocal(r.EndUtc);
            var name = r.GroupTitle ?? r.Title ?? r.Subject;

            var meeting = new StudentMeeting(r.Id, r.ClassGroupId, date, start, end, name, r.Subject, r.Teacher, r.Kind,
                r.Status, r.CancellationReason, r.MeetingUrl, r.EndUtc <= now, r.Participant?.Attendance);

            var hidden = forParent && r.Participant is { IsVisibleToParent: false };
            return new StudentHistoryEntry(meeting, r.Participant?.MinutesAttended,
                hidden ? null : r.Participant?.PerformanceRating,
                hidden ? null : r.Participant?.TeacherComment, r.Topics, r.Homework);
        })];
    }

    private static Expression<Func<Session, bool>> BelongsTo(Guid studentId) =>
        s => s.Participants.Any(p => p.StudentId == studentId)
            || s.ClassGroup.Members.Any(m => m.StudentId == studentId
                && m.JoinedAtUtc <= s.EndUtc
                && (m.Status == MemberStatus.Active || (m.EndedAtUtc != null && s.StartUtc < m.EndedAtUtc)));

    private static DateOnly Monday(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
