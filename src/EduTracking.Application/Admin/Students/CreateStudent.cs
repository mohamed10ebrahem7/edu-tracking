using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using EduTracking.Domain;

namespace EduTracking.Application.Admin;

public sealed record CreateStudentCommand(StudentFormViewModel Form) : ICommand<AccountResult>;

internal sealed class CreateStudentCommandHandler(IApplicationDbContext db, AccountManager accounts, StudentAdminSupport shared) : ICommandHandler<CreateStudentCommand, AccountResult>
{
    public Task<AccountResult> Handle(CreateStudentCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;

        var password = string.IsNullOrWhiteSpace(form.TemporaryPassword)
            ? AccountManager.GenerateTemporaryPassword()
            : form.TemporaryPassword;

        return accounts.InTransactionAsync(async () =>
        {
            var account = new NewAccount(form.FullName, form.UserName, form.Email, form.Phone);
            var (user, error) = await accounts.CreateUserAsync(account, AppRoles.Student, password);

            if (user is null)
            {
                return AccountResult.Fail(error!);
            }

            db.Students.Add(new Student
            {
                UserId = user.Id,
                GradeLevel = form.GradeLevel,
                DateOfBirth = form.DateOfBirth,
                School = form.School,
                Notes = form.Notes
            });

            shared.AddGuardians(user.Id, form.ParentIds, hasPrimaryContact: false);

            await db.SaveChangesAsync();
            return AccountResult.Ok(password);
        });
    }
}
