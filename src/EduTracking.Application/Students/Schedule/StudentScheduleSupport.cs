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
public sealed class StudentScheduleSupport(IApplicationDbContext db)
{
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
    internal async Task<List<StudentHistoryEntry>> LoadAsync(Guid studentId, WallClock clock,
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

    internal static Expression<Func<Session, bool>> BelongsTo(Guid studentId) =>
        s => s.Participants.Any(p => p.StudentId == studentId)
            || s.ClassGroup.Members.Any(m => m.StudentId == studentId
                && m.JoinedAtUtc <= s.EndUtc
                && (m.Status == MemberStatus.Active || (m.EndedAtUtc != null && s.StartUtc < m.EndedAtUtc)));

    internal static DateOnly Monday(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
