using EduTracking.Application.Accounts;
using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduTracking.Application.Admin;

/// <summary>Approving or declining accounts that signed up while the school requires approval.</summary>
public class AdminApprovalService(
    IApplicationDbContext db,
    AccountAdminService accounts,
    UserManager<ApplicationUser> userManager,
    IOptions<RegistrationOptions> registration)
{
    public async Task<AdminApprovalsViewModel> GetAsync(string currentUserName)
    {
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

    public Task<int> CountAsync() => db.Users.CountAsync(u => u.AwaitingApproval);

    /// <summary>Activates a waiting account so it can sign in.</summary>
    public async Task<AccountResult> ApproveAsync(Guid id)
    {
        if (!await db.Users.AnyAsync(u => u.Id == id && u.AwaitingApproval))
        {
            return AccountResult.Fail(T("That account is not waiting for approval."));
        }

        return await accounts.SetActiveAsync(id, true);
    }

    /// <summary>Leaves a waiting account deactivated; it can still be activated later from the user lists.</summary>
    public async Task<AccountResult> DeclineAsync(Guid id)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.AwaitingApproval);
        if (user is null)
        {
            return AccountResult.Fail(T("That account is not waiting for approval."));
        }

        user.AwaitingApproval = false;
        user.IsActive = false;
        await db.SaveChangesAsync();
        await userManager.UpdateSecurityStampAsync(user);
        return AccountResult.Ok();
    }
}
