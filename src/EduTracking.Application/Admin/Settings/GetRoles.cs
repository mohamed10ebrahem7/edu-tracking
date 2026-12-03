using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetRolesQuery(string CurrentUserName) : IQuery<AdminRolesViewModel>;

internal sealed class GetRolesQueryHandler(IApplicationDbContext db) : IQueryHandler<GetRolesQuery, AdminRolesViewModel>
{
    public async Task<AdminRolesViewModel> Handle(GetRolesQuery request, CancellationToken cancellationToken)
    {
        var currentUserName = request.CurrentUserName;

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
                var info = AdminSettingsSupport.RoleInfo[role];
                return new RoleRow(role, info.Tone, info.ListAction, holders.Count,
                    holders.Count(u => u.IsActive && !u.MustChangePassword),
                    holders.Count(u => u.IsActive && u.MustChangePassword),
                    holders.Count(u => !u.IsActive),
                    info.CanDo);
            })]
        };
    }
}
