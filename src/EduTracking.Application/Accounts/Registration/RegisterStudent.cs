using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using EduTracking.Domain;

namespace EduTracking.Application.Accounts;

public sealed record RegisterStudentCommand(StudentRegistrationForm Form) : ICommand<RegistrationResult>;

internal sealed class RegisterStudentCommandHandler(IApplicationDbContext db, AccountManager accounts, RegistrationSupport shared) : ICommandHandler<RegisterStudentCommand, RegistrationResult>
{
    public Task<RegistrationResult> Handle(RegisterStudentCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;
        return accounts.InTransactionAsync(async () =>
        {
            if (shared.Check(form) is { } invalid)
            {
                return RegistrationResult.Fail(invalid);
            }

            if (form.DateOfBirth is { } born && (born > DateOnly.FromDateTime(DateTime.UtcNow) || born.Year < 1900))
            {
                return RegistrationResult.Fail(T("Enter a real date of birth, or leave it empty."));
            }

            var (user, error) = await shared.CreateAsync(form, AppRoles.Student);
            if (user is null)
            {
                return RegistrationResult.Fail(error!);
            }

            db.Students.Add(new Student
            {
                UserId = user.Id,
                GradeLevel = form.GradeLevel,
                School = RegistrationSupport.Clean(form.School),
                DateOfBirth = form.DateOfBirth
            });
            await db.SaveChangesAsync();

            return new RegistrationResult(true, null, user.Id, user.AwaitingApproval);
        }, r => r.Succeeded);
    }
}
