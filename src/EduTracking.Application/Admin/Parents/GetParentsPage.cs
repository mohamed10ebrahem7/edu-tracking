using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetParentsPageQuery(ParentFilter Filter, string CurrentUserName) : IQuery<ParentsPageViewModel>;

internal sealed class GetParentsPageQueryHandler(IApplicationDbContext db, ParentAdminSupport shared) : IQueryHandler<GetParentsPageQuery, ParentsPageViewModel>
{
    public async Task<ParentsPageViewModel> Handle(GetParentsPageQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        var currentUserName = request.CurrentUserName;

        var query = ParentAdminSupport.ApplyFilters(db.Parents.AsQueryable(), filter);

        var totalItems = await query.CountAsync();
        var currentPage = Math.Max(1, filter.Page);

        var parents = await query
            .OrderBy(p => p.User.FullName)
            .Skip((currentPage - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(p => new ParentRow
            {
                Id = p.UserId,
                Name = p.User.FullName,
                Email = p.User.Email,
                Phone = p.User.PhoneNumber,
                Children = p.Children
                    .Select(c => new ChildLink(c.Student.User.FullName, c.Relationship, c.IsPrimaryContact))
                    .ToList(),
                Status = !p.User.IsActive
                    ? (p.User.AwaitingApproval ? AccountStatus.AwaitingApproval : AccountStatus.Inactive)
                    : p.User.MustChangePassword ? AccountStatus.Pending : AccountStatus.Active,
                IsActive = p.User.IsActive,
                IsSelfRegistered = p.User.IsSelfRegistered,
                JoinedUtc = p.User.CreatedAtUtc
            })
            .ToListAsync();

        return new ParentsPageViewModel
        {
            CurrentUserName = currentUserName,
            Parents = parents,
            Stats = await shared.GetStatsAsync(),
            Filter = filter,
            Page = new PageInfo { Current = currentPage, Size = filter.PageSize, TotalItems = totalItems }
        };
    }
}
