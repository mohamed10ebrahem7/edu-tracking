using EduTracking.Domain.Common;
using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>
/// The Users &gt; Admins screens. Unlike teachers and students an admin has no profile
/// table, so this works straight on the accounts in the Admin role. It also guards
/// against an admin locking everyone, or themselves, out of the panel.
/// </summary>
public sealed class AdminUserSupport(IApplicationDbContext db)
{
    // ---------- helpers ----------

    /// <summary>Accounts in the Admin role. There is no Admins table to query.</summary>
    internal IQueryable<ApplicationUser> AdminUsers() =>
        from user in db.Users
        join userRole in db.UserRoles on user.Id equals userRole.UserId
        join role in db.Roles on userRole.RoleId equals role.Id
        where role.Name == AppRoles.Admin
        select user;

    internal static IQueryable<ApplicationUser> ApplyFilters(IQueryable<ApplicationUser> query, AdminFilter filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(u =>
                u.SearchName.Contains(SearchText.Normalize(search)) ||
                u.Email!.Contains(search) ||
                u.UserName!.Contains(search));
        }

        return filter.Status switch
        {
            AccountStatus.Active => query.Where(u => u.IsActive && !u.MustChangePassword),
            AccountStatus.Pending => query.Where(u => u.IsActive && u.MustChangePassword),
            AccountStatus.Inactive => query.Where(u => !u.IsActive && !u.AwaitingApproval),
            AccountStatus.AwaitingApproval => query.Where(u => u.AwaitingApproval),
            _ => query
        };
    }

    internal async Task<IReadOnlyList<StatCard>> GetStatsAsync()
    {
        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var total = await AdminUsers().CountAsync();
        var active = await AdminUsers().CountAsync(u => u.IsActive);
        var pending = await AdminUsers().CountAsync(u => u.IsActive && u.MustChangePassword);
        var addedThisMonth = await AdminUsers().CountAsync(u => u.CreatedAtUtc >= monthStart);

        return
        [
            new StatCard(N("Total Admins"), total.ToString(), null, "bi-shield-lock", "purple"),
            new StatCard(N("Active"), active.ToString(), null, "bi-check2-circle", "green"),
            new StatCard(N("Awaiting First Sign-in"), pending.ToString(), null, "bi-hourglass-split", "orange"),
            new StatCard(N("Added This Month"), addedThisMonth.ToString(), null, "bi-person-plus", "blue")
        ];
    }
}
