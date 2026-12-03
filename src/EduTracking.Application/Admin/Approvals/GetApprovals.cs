using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduTracking.Application.Admin;

public sealed record GetApprovalsQuery(string CurrentUserName) : IQuery<AdminApprovalsViewModel>;

internal sealed class GetApprovalsQueryHandler(IApplicationDbContext db, IOptions<RegistrationOptions> registration) : IQueryHandler<GetApprovalsQuery, AdminApprovalsViewModel>
{
    public async Task<AdminApprovalsViewModel> Handle(GetApprovalsQuery request, CancellationToken cancellationToken)
    {
        var currentUserName = request.CurrentUserName;

        var waiting = await db.Users
            .AsNoTracking()
            .Where(u => u.AwaitingApproval)
            .OrderBy(u => u.CreatedAtUtc)
            .Select(u => new
            {
                u.Id, u.FullName, u.UserName, u.Email, u.PhoneNumber, u.CreatedAtUtc,
                Role = db.UserRoles.Where(ur => ur.UserId == u.Id).Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name).FirstOrDefault(),
                Student = db.Students.Where(s => s.UserId == u.Id).Select(s => new
                {
                    s.GradeLevel,
                    s.School,
                    Parents = s.Parents.Select(p => p.Parent.User.FullName).ToList()
                }).FirstOrDefault()
            })
            .ToListAsync();

        return new AdminApprovalsViewModel
        {
            CurrentUserName = currentUserName,
            SignUpEnabled = registration.Value.Enabled,
            ApprovalRequired = registration.Value.RequireApproval,
            Waiting = [.. waiting.Select(u => new ApprovalRow(u.Id, u.FullName, u.UserName ?? "", u.Role ?? "—", u.Email, u.PhoneNumber,
                u.CreatedAtUtc, u.Student?.GradeLevel, u.Student?.School, u.Student?.Parents ?? []))]
        };
    }
}
