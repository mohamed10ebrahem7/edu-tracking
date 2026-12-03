using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetAdminSessionsQuery(Guid AdminId, string CurrentUserName, DateOnly? Week, Guid? TeacherId, string? Status) : IQuery<AdminSessionsViewModel>;

internal sealed class GetAdminSessionsQueryHandler(IApplicationDbContext db, AdminLookups classes, AdminDashboardSupport dashboard) : IQueryHandler<GetAdminSessionsQuery, AdminSessionsViewModel>
{
    public async Task<AdminSessionsViewModel> Handle(GetAdminSessionsQuery request, CancellationToken cancellationToken)
    {
        var adminId = request.AdminId;
        var currentUserName = request.CurrentUserName;
        var week = request.Week;
        var teacherId = request.TeacherId;
        var status = request.Status;

        var clock = await classes.AdminClockAsync(adminId);
        var today = clock.Today();
        var weekStart = AdminSessionsSupport.Monday(week ?? today);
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
            ThisWeekStart = AdminSessionsSupport.Monday(today),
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
}
