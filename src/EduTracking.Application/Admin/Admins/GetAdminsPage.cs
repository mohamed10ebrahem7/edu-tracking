using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetAdminsPageQuery(AdminFilter Filter, Guid CurrentUserId, string CurrentUserName) : IQuery<AdminsPageViewModel>;

internal sealed class GetAdminsPageQueryHandler(AdminUserSupport shared) : IQueryHandler<GetAdminsPageQuery, AdminsPageViewModel>
{
    public async Task<AdminsPageViewModel> Handle(GetAdminsPageQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        var currentUserId = request.CurrentUserId;
        var currentUserName = request.CurrentUserName;

        var query = AdminUserSupport.ApplyFilters(shared.AdminUsers(), filter);

        var totalItems = await query.CountAsync();
        var currentPage = Math.Max(1, filter.Page);

        var admins = await query
            .OrderBy(u => u.FullName)
            .Skip((currentPage - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(u => new AdminRow
            {
                Id = u.Id,
                Name = u.FullName,
                UserName = u.UserName!,
                Email = u.Email,
                Phone = u.PhoneNumber,
                Status = !u.IsActive
                    ? (u.AwaitingApproval ? AccountStatus.AwaitingApproval : AccountStatus.Inactive)
                    : u.MustChangePassword ? AccountStatus.Pending : AccountStatus.Active,
                IsActive = u.IsActive,
                IsCurrentUser = u.Id == currentUserId,
                JoinedUtc = u.CreatedAtUtc
            })
            .ToListAsync();

        return new AdminsPageViewModel
        {
            CurrentUserName = currentUserName,
            Admins = admins,
            Stats = await shared.GetStatsAsync(),
            ActiveAdmins = await shared.AdminUsers().CountAsync(u => u.IsActive),
            Filter = filter,
            Page = new PageInfo { Current = currentPage, Size = filter.PageSize, TotalItems = totalItems }
        };
    }
}
