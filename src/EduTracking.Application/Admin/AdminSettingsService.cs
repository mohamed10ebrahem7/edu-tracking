using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>The activity log and the roles overview.</summary>
public class AdminSettingsService(IApplicationDbContext db, AdminActivityService activity, AdminClassService classes)
{
    public async Task<AdminActivityLogViewModel> GetActivityLogAsync(Guid adminId, string currentUserName, ActivityKind? kind, int page)
    {
        page = Math.Max(1, page);
        var clock = await classes.AdminClockAsync(adminId);
        var now = DateTime.UtcNow;
        var entries = await activity.GetAsync(AdminActivityLogViewModel.PageSize + 1, (page - 1) * AdminActivityLogViewModel.PageSize, kind);

        return new AdminActivityLogViewModel
        {
            CurrentUserName = currentUserName,
            ZoneName = clock.ZoneName,
            Kind = kind,
            Page = page,
            HasMore = entries.Count > AdminActivityLogViewModel.PageSize,
            Entries = [.. entries.Take(AdminActivityLogViewModel.PageSize).Select(e =>
            {
                var (date, time) = clock.ToLocal(e.AtUtc);
                return new ActivityLogRow(date.ToDateTime(time), AdminActivityService.TimeAgo(e.AtUtc, now), e);
            })]
        };
    }

    /// <summary>What each role is for. Roles are fixed in code (<see cref="AppRoles"/>), not configurable.</summary>
    private static readonly Dictionary<string, (string Tone, string ListAction, string[] CanDo)> RoleInfo = new()
    {
        [AppRoles.Admin] = ("blue", "Admins", [
            N("Create, edit, deactivate and reset the password of every account"),
            N("Link parents to children"),
            N("See every class, meeting, exam and report (read-only)")]),
        [AppRoles.Teacher] = ("green", "Teachers", [
            N("Set working hours and time off, create and run classes"),
            N("Approve or decline join requests, remove students"),
            N("Take attendance, rate students, write session reports"),
            N("Set exams, mark them and release results")]),
        [AppRoles.Student] = ("purple", "Students", [
            N("Find classes for their grade and ask to join"),
            N("See their schedule, past sessions, feedback and released marks")]),
        [AppRoles.Parent] = ("orange", "Parents", [
            N("Follow each linked child's schedule, classes and released marks"),
            N("Ask to join classes for a child, withdraw requests, leave classes"),
            N("Teacher feedback marked as not for parents stays hidden")])
    };

    public async Task<AdminRolesViewModel> GetRolesAsync(string currentUserName)
    {
        var users = await db.UserRoles
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
            .Join(db.Users, x => x.UserId, u => u.Id, (x, u) => new { x.Name, u.IsActive, u.MustChangePassword })
            .ToListAsync();

        return new AdminRolesViewModel
        {
            CurrentUserName = currentUserName,
            Roles = [.. AppRoles.All.Select(role =>
            {
                var holders = users.Where(u => u.Name == role).ToList();
                var info = RoleInfo[role];
                return new RoleRow(role, info.Tone, info.ListAction, holders.Count,
                    holders.Count(u => u.IsActive && !u.MustChangePassword),
                    holders.Count(u => u.IsActive && u.MustChangePassword),
                    holders.Count(u => !u.IsActive),
                    info.CanDo);
            })]
        };
    }
}
