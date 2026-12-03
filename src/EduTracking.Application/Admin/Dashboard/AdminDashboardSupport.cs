using EduTracking.Domain;
using EduTracking.Domain.Common;

namespace EduTracking.Application.Admin;

/// <summary>The admin dashboard, read from the database on every request.</summary>
public sealed class AdminDashboardSupport(IApplicationDbContext db)
{
    public const int RecentUserCount = 6;

    public const int ActivityCount = 8;

    /// <summary>
    /// Past meetings that had students but are missing attendance or a report: the same rule
    /// as the teacher's "needs attention" list, across every teacher.
    /// </summary>
    internal IQueryable<Session> NeedsAttention(DateTime nowUtc) =>
        db.Sessions.Where(s => s.EndUtc <= nowUtc
            && s.Status != SessionStatus.Cancelled
            && s.Status != SessionStatus.CancelledByTeacher
            && (s.Status != SessionStatus.Completed || s.Report == null)
            && (s.Participants.Any() || s.ClassGroup.Members.Any(m => m.JoinedAtUtc <= s.EndUtc
                && (m.Status == MemberStatus.Active || (m.EndedAtUtc != null && s.StartUtc < m.EndedAtUtc)))));

    internal static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
