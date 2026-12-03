using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record UpdateAdminCommand(AdminFormViewModel Form) : ICommand<AccountResult>;

internal sealed class UpdateAdminCommandHandler(IApplicationDbContext db, AccountManager accounts, AdminUserSupport shared) : ICommandHandler<UpdateAdminCommand, AccountResult>
{
    public async Task<AccountResult> Handle(UpdateAdminCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;

        var user = await shared.AdminUsers().FirstOrDefaultAsync(u => u.Id == form.Id);
        if (user is null)
        {
            return AccountResult.Fail(T("That admin no longer exists."));
        }

        user.FullName = form.FullName.Trim();
        user.PhoneNumber = form.Phone;

        var emailError = await accounts.UpdateEmailAsync(user, form.Email);
        if (emailError is not null)
        {
            return AccountResult.Fail(emailError);
        }

        await db.SaveChangesAsync();
        return AccountResult.Ok();
    }
}
