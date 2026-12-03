using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Accounts;

public sealed record ResetAccountPasswordCommand(Guid Id) : ICommand<AccountResult>;

internal sealed class ResetAccountPasswordCommandHandler(IApplicationDbContext db, UserManager<ApplicationUser> userManager) : ICommandHandler<ResetAccountPasswordCommand, AccountResult>
{
    public async Task<AccountResult> Handle(ResetAccountPasswordCommand request, CancellationToken cancellationToken)
    {
        var id = request.Id;

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null)
        {
            return AccountResult.Fail(T("That user no longer exists."));
        }

        var password = AccountManager.GenerateTemporaryPassword();
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var reset = await userManager.ResetPasswordAsync(user, token, password);

        if (!reset.Succeeded)
        {
            return AccountResult.Fail(AccountManager.Describe(reset));
        }

        user.MustChangePassword = true;
        await db.SaveChangesAsync();

        return AccountResult.Ok(password);
    }
}
