using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using EduTracking.Domain;

namespace EduTracking.Application.Admin;

public sealed record CreateTeacherCommand(TeacherFormViewModel Form) : ICommand<AccountResult>;

internal sealed class CreateTeacherCommandHandler(IApplicationDbContext db, AccountManager accounts, TeacherAdminSupport shared) : ICommandHandler<CreateTeacherCommand, AccountResult>
{
    public Task<AccountResult> Handle(CreateTeacherCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;

        var password = string.IsNullOrWhiteSpace(form.TemporaryPassword)
            ? AccountManager.GenerateTemporaryPassword()
            : form.TemporaryPassword;

        return accounts.InTransactionAsync(async () =>
        {
            var account = new NewAccount(form.FullName, form.UserName, form.Email, form.Phone);
            var (user, error) = await accounts.CreateUserAsync(account, AppRoles.Teacher, password);

            if (user is null)
            {
                return AccountResult.Fail(error!);
            }

            db.Teachers.Add(new Teacher
            {
                UserId = user.Id,
                Bio = form.Bio,
                HourlyRate = form.HourlyRate,
                DefaultSessionMinutes = form.DefaultSessionMinutes,
                MinBookingNoticeHours = form.MinBookingNoticeHours,
                CancellationCutoffHours = form.CancellationCutoffHours,
                IsAcceptingBookings = form.IsAcceptingBookings,
                AutoApproveBookings = form.AutoApproveBookings
            });

            shared.AddSubjects(user.Id, form.SubjectIds);

            await db.SaveChangesAsync();
            return AccountResult.Ok(password);
        });
    }
}
