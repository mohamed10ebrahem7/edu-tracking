using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Accounts;

public sealed record SetAccountActiveCommand(Guid Id, bool IsActive) : ICommand<AccountResult>;

internal sealed class SetAccountActiveCommandHandler(IApplicationDbContext db, UserManager<ApplicationUser> userManager) : ICommandHandler<SetAccountActiveCommand, AccountResult>
{
    public async Task<AccountResult> Handle(SetAccountActiveCommand request, CancellationToken cancellationToken)
    {
        var id = request.Id;
        var isActive = request.IsActive;

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null)
        {
            return AccountResult.Fail(T("That user no longer exists."));
        }

        user.IsActive = isActive;

        // Activating approves a waiting sign-up; deactivating ends the wait too.
        user.AwaitingApproval = false;
        await db.SaveChangesAsync();

        // Invalidates any cookie the user is still holding.
        await userManager.UpdateSecurityStampAsync(user);

        return AccountResult.Ok();
    }
}
