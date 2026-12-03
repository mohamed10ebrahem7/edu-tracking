using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

/// <summary>Leaves a waiting account deactivated; it can still be activated later from the user lists.</summary>
public sealed record DeclineAccountCommand(Guid Id) : ICommand<AccountResult>;

internal sealed class DeclineAccountCommandHandler(IApplicationDbContext db, UserManager<ApplicationUser> userManager) : ICommandHandler<DeclineAccountCommand, AccountResult>
{
    public async Task<AccountResult> Handle(DeclineAccountCommand request, CancellationToken cancellationToken)
    {
        var id = request.Id;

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
