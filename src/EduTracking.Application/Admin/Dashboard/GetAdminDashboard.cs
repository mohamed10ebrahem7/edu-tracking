using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using EduTracking.Domain.Identity;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetAdminDashboardQuery(Guid AdminId, string CurrentUserName, string? RecentUsersRole) : IQuery<AdminDashboardViewModel>;

internal sealed class GetAdminDashboardQueryHandler(IApplicationDbContext db, AdminActivityFeed activity, AdminDashboardSupport shared) : IQueryHandler<GetAdminDashboardQuery, AdminDashboardViewModel>
{
    public async Task<AdminDashboardViewModel> Handle(GetAdminDashboardQuery request, CancellationToken cancellationToken)
    {
        var adminId = request.AdminId;
        var currentUserName = request.CurrentUserName;
        var recentUsersRole = request.RecentUsersRole;

        var clock = new WallClock(await db.Users.Where(u => u.Id == adminId).Select(u => u.TimeZoneId).FirstOrDefaultAsync());
        var now = DateTime.UtcNow;
        var today = clock.Today();
        var monthStart = clock.StartOfDayUtc(new DateOnly(today.Year, today.Month, 1));
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var weekFromUtc = clock.StartOfDayUtc(weekStart);
        var weekToUtc = clock.StartOfDayUtc(weekStart.AddDays(7));
        var lastWeekFromUtc = clock.StartOfDayUtc(weekStart.AddDays(-7));

        var roleCounts = await db.UserRoles
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
            .GroupBy(name => name)
            .Select(g => new { Role = g.Key!, Count = g.Count() })
            .ToDictionaryAsync(g => g.Role, g => g.Count);

        var newThisMonth = await db.UserRoles
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
            .Join(db.Users, x => x.UserId, u => u.Id, (x, u) => new { x.Name, u.CreatedAtUtc })
            .Where(x => x.CreatedAtUtc >= monthStart)
            .GroupBy(x => x.Name)
            .Select(g => new { Role = g.Key!, Count = g.Count() })
            .ToDictionaryAsync(g => g.Role, g => g.Count);

        var totalUsers = await db.Users.CountAsync();
        var totalNew = await db.Users.CountAsync(u => u.CreatedAtUtc >= monthStart);

        var meetings = db.Sessions.Where(s => s.Status != SessionStatus.Cancelled && s.Status != SessionStatus.CancelledByTeacher);
        var thisWeek = await meetings.CountAsync(s => s.StartUtc >= weekFromUtc && s.StartUtc < weekToUtc);
        var lastWeek = await meetings.CountAsync(s => s.StartUtc >= lastWeekFromUtc && s.StartUtc < weekFromUtc);

        int Count(string role) => roleCounts.GetValueOrDefault(role);
        string? Growth(int added) => added > 0 ? T("+{0} this month", added) : T("No new accounts this month");

        var stats = new List<StatCard>
        {
            new(N("Total Users"), totalUsers.ToString(), Growth(totalNew), "bi-people", "purple"),
            new(N("Students"), Count(AppRoles.Student).ToString(), Growth(newThisMonth.GetValueOrDefault(AppRoles.Student)), "bi-mortarboard", "green"),
            new(N("Teachers"), Count(AppRoles.Teacher).ToString(), Growth(newThisMonth.GetValueOrDefault(AppRoles.Teacher)), "bi-person-badge", "blue"),
            new(N("Parents"), Count(AppRoles.Parent).ToString(), Growth(newThisMonth.GetValueOrDefault(AppRoles.Parent)), "bi-people-fill", "orange"),
            new(N("Meetings (This Week)"), thisWeek.ToString(),
                thisWeek > lastWeek ? T("+{0} on last week", thisWeek - lastWeek) : T("{0} last week", lastWeek), "bi-calendar-week", "indigo")
        };

        // ---------- system overview ----------

        var todayFrom = clock.StartOfDayUtc(today);
        var todayTo = clock.StartOfDayUtc(today.AddDays(1));
        var meetingsToday = await meetings.CountAsync(s => s.StartUtc >= todayFrom && s.StartUtc < todayTo);
        var inProgress = await meetings.CountAsync(s => s.StartUtc <= now && s.EndUtc > now);
        var examsThisWeek = await db.Exams.CountAsync(e => e.IsPublished && e.ScheduledAtUtc >= weekFromUtc && e.ScheduledAtUtc < weekToUtc);
        var needsAttention = await shared.NeedsAttention(now).CountAsync();
        var waiting = await db.BookingRequests.CountAsync(r => r.Status == BookingRequestStatus.Pending);
        var awaitingApproval = await db.Users.CountAsync(u => u.AwaitingApproval);
        var awaitingRelease = await db.Exams.CountAsync(e => e.ResultsReleasedAtUtc == null && e.Attempts.Any(a => a.Score != null));

        var overview = new List<OverviewItem>
        {
            new(N("Accounts Awaiting Approval"), awaitingApproval.ToString(), awaitingApproval == 0 ? T("None") : T("Sign-ups to check"),
                awaitingApproval == 0 ? "green" : "orange", "bi-person-check", "/Admin/Approvals"),
            new(N("Meetings Today"), T("{0} scheduled", meetingsToday), inProgress > 0 ? T("{0} live", inProgress) : T("Today"),
                inProgress > 0 ? "green" : "blue", "bi-broadcast", "/Admin/Sessions"),
            new(N("Exams This Week"), examsThisWeek.ToString(), N("Published"), "blue", "bi-file-earmark-text", "/Admin/Exams?status=Upcoming"),
            new(N("Meetings Needing Attention"), needsAttention.ToString(), needsAttention == 0 ? T("All done") : T("No attendance or report"),
                needsAttention == 0 ? "green" : "orange", "bi-clipboard-data", "/Admin/Sessions?status=NeedsAttention"),
            new(N("Join Requests Waiting"), waiting.ToString(), waiting == 0 ? T("None") : T("Teachers to answer"),
                waiting == 0 ? "green" : "orange", "bi-hourglass-split", "/Admin/Classes"),
            new(N("Marks Not Released"), awaitingRelease.ToString(), awaitingRelease == 0 ? T("None") : T("Exams with hidden marks"),
                awaitingRelease == 0 ? "green" : "gray", "bi-award", "/Admin/Exams?status=AwaitingRelease")
        };

        // ---------- recent users ----------

        var recentQuery = db.Users.AsQueryable();
        var role = AppRoles.All.FirstOrDefault(r => string.Equals(r, recentUsersRole, StringComparison.OrdinalIgnoreCase));
        if (role is not null)
        {
            recentQuery = recentQuery.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)));
        }

        var recent = await recentQuery
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAtUtc)
            .Take(AdminDashboardSupport.RecentUserCount)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                u.IsActive,
                u.MustChangePassword,
                u.CreatedAtUtc,
                Role = db.UserRoles.Where(ur => ur.UserId == u.Id).Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name).FirstOrDefault()
            })
            .ToListAsync();

        var feed = await activity.GetAsync(AdminDashboardSupport.ActivityCount);

        return new AdminDashboardViewModel
        {
            CurrentUserName = currentUserName,
            ZoneName = clock.ZoneName,
            Stats = stats,
            Distribution = new UserDistribution
            {
                Total = totalUsers,
                Slices =
                [
                    new(N("Students"), Count(AppRoles.Student), "purple"),
                    new(N("Teachers"), Count(AppRoles.Teacher), "green"),
                    new(N("Parents"), Count(AppRoles.Parent), "orange"),
                    new(N("Admins"), Count(AppRoles.Admin), "blue")
                ]
            },
            RecentActivities = [.. feed.Select(e => new ActivityItem(e.Title, AdminActivityFeed.TimeAgo(e.AtUtc, now), e.Icon, e.Tone, e.Link))],
            SystemOverview = overview,
            RecentUsersRole = role,
            RecentUsers = [.. recent.Select(u => new RecentUser(u.Id, u.FullName, u.Role ?? "—", u.Email,
                !u.IsActive ? AccountStatus.Inactive : u.MustChangePassword ? AccountStatus.Pending : AccountStatus.Active,
                AdminDashboardSupport.Local(clock, u.CreatedAtUtc).ToString(Ui.Pattern("MMM d, yyyy"))))],
            QuickActions =
            [
                new(N("Add New Student"), "bi-person-plus", "purple", "CreateStudent"),
                new(N("Add New Teacher"), "bi-person-badge", "green", "CreateTeacher"),
                new(N("Add New Parent"), "bi-people", "blue", "CreateParent"),
                new(N("Add New Admin"), "bi-shield-plus", "orange", "CreateAdmin")
            ]
        };
    }
}
