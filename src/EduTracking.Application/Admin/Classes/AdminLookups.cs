using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>
/// Management &gt; Classes. Read-only: classes belong to their teacher, who creates, edits and
/// fills them; the admin sees all of them in one place.
/// </summary>
public sealed class AdminLookups(IApplicationDbContext db)
{
    internal async Task<WallClock> AdminClockAsync(Guid adminId) =>
        new(await db.Users.Where(u => u.Id == adminId).Select(u => u.TimeZoneId).FirstOrDefaultAsync());

    /// <summary>
    /// Meetings with how much has been recorded. "Expected" counts the students who were in the
    /// class at the time of the meeting, the same rule the teacher's attendance list uses.
    /// </summary>
    internal async Task<IReadOnlyList<AdminMeetingRow>> MeetingsAsync(IQueryable<Session> sessions, WallClock clock)
    {
        var now = DateTime.UtcNow;
        var rows = await sessions
            .AsNoTracking()
            .Select(s => new
            {
                s.Id, s.ClassGroupId, Name = s.ClassGroup.Title ?? (IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name), Teacher = s.Teacher.User.FullName,
                s.StartUtc, s.EndUtc, s.Status,
                Marked = s.Participants.Count(p => p.Attendance != AttendanceStatus.NotMarked),
                Expected = s.ClassGroup.Members.Count(m => m.JoinedAtUtc <= s.EndUtc
                    && (m.Status == MemberStatus.Active || (m.EndedAtUtc != null && s.StartUtc < m.EndedAtUtc))),
                HasReport = s.Report != null
            })
            .ToListAsync();

        return [.. rows.Select(r =>
        {
            var (date, start) = clock.ToLocal(r.StartUtc);
            var (_, end) = clock.ToLocal(r.EndUtc);
            return new AdminMeetingRow(r.Id, r.ClassGroupId, r.Name, r.Teacher, date, start, end, r.Status, r.EndUtc <= now,
                r.Marked, Math.Max(r.Expected, r.Marked), r.HasReport);
        })];
    }
}
