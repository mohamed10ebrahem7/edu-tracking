using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using EduTracking.Domain;

namespace EduTracking.Application.Admin;

public sealed record CreateParentCommand(ParentFormViewModel Form) : ICommand<AccountResult>;

internal sealed class CreateParentCommandHandler(IApplicationDbContext db, AccountManager accounts, ParentAdminSupport shared) : ICommandHandler<CreateParentCommand, AccountResult>
{
    public Task<AccountResult> Handle(CreateParentCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;

        var password = string.IsNullOrWhiteSpace(form.TemporaryPassword)
            ? AccountManager.GenerateTemporaryPassword()
            : form.TemporaryPassword;

        return accounts.InTransactionAsync(async () =>
        {
            var account = new NewAccount(form.FullName, form.UserName, form.Email, form.Phone);
            var (user, error) = await accounts.CreateUserAsync(account, AppRoles.Parent, password);

            if (user is null)
            {
                return AccountResult.Fail(error!);
            }

            db.Parents.Add(new Parent { UserId = user.Id });

            foreach (var studentId in form.StudentIds.Distinct())
            {
                db.ParentStudents.Add(new ParentStudent
                {
                    ParentId = user.Id,
                    StudentId = studentId,
                    Relationship = form.Relationship,
                    IsPrimaryContact = form.IsPrimaryContact
                });
            }

            await db.SaveChangesAsync();
            await shared.SetPrimaryContactsAsync(form.StudentIds, user.Id, form.IsPrimaryContact);

            return AccountResult.Ok(password);
        });
    }
}
