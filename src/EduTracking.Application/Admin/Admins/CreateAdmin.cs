using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;

namespace EduTracking.Application.Admin;

public sealed record CreateAdminCommand(AdminFormViewModel Form) : ICommand<AccountResult>;

internal sealed class CreateAdminCommandHandler(AccountManager accounts) : ICommandHandler<CreateAdminCommand, AccountResult>
{
    public Task<AccountResult> Handle(CreateAdminCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;

        var password = string.IsNullOrWhiteSpace(form.TemporaryPassword)
            ? AccountManager.GenerateTemporaryPassword()
            : form.TemporaryPassword;

        // No profile row to add, but the transaction keeps the account and its role
        // assignment from landing separately.
        return accounts.InTransactionAsync(async () =>
        {
            var account = new NewAccount(form.FullName, form.UserName, form.Email, form.Phone);
            var (user, error) = await accounts.CreateUserAsync(account, AppRoles.Admin, password);

            return user is null ? AccountResult.Fail(error!) : AccountResult.Ok(password);
        });
    }
}
