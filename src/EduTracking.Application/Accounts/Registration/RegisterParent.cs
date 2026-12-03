using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using EduTracking.Domain;

namespace EduTracking.Application.Accounts;

public sealed record RegisterParentCommand(ParentRegistrationForm Form) : ICommand<RegistrationResult>;

internal sealed class RegisterParentCommandHandler(IApplicationDbContext db, AccountManager accounts, RegistrationSupport shared) : ICommandHandler<RegisterParentCommand, RegistrationResult>
{
    public Task<RegistrationResult> Handle(RegisterParentCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;
        return accounts.InTransactionAsync(async () =>
        {
            if (shared.Check(form) is { } invalid)
            {
                return RegistrationResult.Fail(invalid);
            }

            var (user, error) = await shared.CreateAsync(form, AppRoles.Parent);
            if (user is null)
            {
                return RegistrationResult.Fail(error!);
            }

            db.Parents.Add(new Parent { UserId = user.Id });
            await db.SaveChangesAsync();

            return new RegistrationResult(true, null, user.Id, user.AwaitingApproval);
        }, r => r.Succeeded);
    }
}
