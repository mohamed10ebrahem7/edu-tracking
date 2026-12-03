using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Accounts;

/// <summary>
/// Replaces the password and clears the "must change" flag. The new password must differ
/// from the current one, so a temporary password cannot simply be confirmed.
/// </summary>
public sealed record ChangePasswordCommand(Guid UserId, string CurrentPassword, string NewPassword) : ICommand<AccountResult>;

internal sealed class ChangePasswordCommandHandler(IApplicationDbContext db, UserManager<ApplicationUser> userManager) : ICommandHandler<ChangePasswordCommand, AccountResult>
{
    public async Task<AccountResult> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var userId = request.UserId;
        var currentPassword = request.CurrentPassword;
        var newPassword = request.NewPassword;

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);
        if (user is null)
        {
            return AccountResult.Fail(T("Your account could not be found."));
        }

        if (currentPassword == newPassword)
        {
            return AccountResult.Fail(T("Choose a new password that is different from the current one."));
        }

        var changed = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!changed.Succeeded)
        {
            return AccountResult.Fail(changed.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch))
                ? T("The current password is not correct.")
                : string.Join(" ", changed.Errors.Select(e => e.Description)));
        }

        if (user.MustChangePassword)
        {
            user.MustChangePassword = false;
            await userManager.UpdateAsync(user);
        }

        return AccountResult.Ok();
    }
}
