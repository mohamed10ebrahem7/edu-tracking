using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>Management &gt; Sessions. Read-only; teachers run their own meetings.</summary>
public class AdminSessionsService(IApplicationDbContext db, AdminClassService classes, AdminDashboardService dashboard)
{
    public async Task<AdminSessionsViewModel> GetAsync(Guid adminId, string currentUserName, DateOnly? week, Guid? teacherId, string? status)
    {
        var clock = await classes.AdminClockAsync(adminId);
        var today = clock.Today();
        var weekStart = Monday(week ?? today);
        var fromUtc = clock.StartOfDayUtc(weekStart);
        var toUtc = clock.StartOfDayUtc(weekStart.AddDays(7));
        var now = DateTime.UtcNow;

        var attentionList = status == AdminSessionsViewModel.NeedsAttention;
        var query = attentionList
            ? dashboard.NeedsAttention(now)
            : db.Sessions.Where(s => s.StartUtc >= fromUtc && s.StartUtc < toUtc);

        // Filter before limiting, so a teacher's meetings are never cut off by other teachers' ones.
        if (teacherId is { } teacher)
        {
            query = query.Where(s => s.TeacherId == teacher);
        }

        query = attentionList
            ? query.OrderByDescending(s => s.StartUtc).Take(AdminSessionsViewModel.AttentionLimit)
            : query.OrderBy(s => s.StartUtc);

        var meetings = await classes.MeetingsAsync(query, clock);
        var shown = status switch
        {
            AdminSessionsViewModel.Upcoming => meetings.Where(m => !m.HasEnded && !m.IsCancelled),
            AdminSessionsViewModel.Completed => meetings.Where(m => m.Status == SessionStatus.Completed),
            AdminSessionsViewModel.Cancelled => meetings.Where(m => m.IsCancelled),
            _ => meetings
        };

        var weekMeetings = status == AdminSessionsViewModel.NeedsAttention
            ? await classes.MeetingsAsync(db.Sessions.Where(s => s.StartUtc >= fromUtc && s.StartUtc < toUtc), clock)
            : meetings;
        var attention = await dashboard.NeedsAttention(now).CountAsync();

        return new AdminSessionsViewModel
        {
            CurrentUserName = currentUserName,
            ZoneName = clock.ZoneName,
            WeekStart = weekStart,
            WeekEnd = weekStart.AddDays(6),
            ThisWeekStart = Monday(today),
            TeacherId = teacherId,
            Status = status,
            Teachers = await db.Teachers.OrderBy(t => t.User.FullName).Select(t => new PersonOption(t.UserId, t.User.FullName)).ToListAsync(),
            Meetings = [.. shown],
            Stats =
            [
                new(N("Meetings this week"), weekMeetings.Count(m => !m.IsCancelled).ToString(), null, "bi-calendar-week", "purple"),
                new(N("Completed"), weekMeetings.Count(m => m.Status == SessionStatus.Completed).ToString(), N("This week"), "bi-check2-circle", "green"),
                new(N("Cancelled"), weekMeetings.Count(m => m.IsCancelled).ToString(), N("This week"), "bi-calendar-x", "red"),
                new(N("Needs attention"), attention.ToString(), N("All past meetings"), "bi-clipboard-data", attention == 0 ? "blue" : "orange")
            ]
        };
    }

    private static DateOnly Monday(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
