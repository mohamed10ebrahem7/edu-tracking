using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record UpdateTeacherCommand(TeacherFormViewModel Form) : ICommand<AccountResult>;

internal sealed class UpdateTeacherCommandHandler(IApplicationDbContext db, AccountManager accounts, TeacherAdminSupport shared) : ICommandHandler<UpdateTeacherCommand, AccountResult>
{
    public async Task<AccountResult> Handle(UpdateTeacherCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;

        var teacher = await db.Teachers
            .Include(t => t.User)
            .Include(t => t.Subjects).ThenInclude(ts => ts.Subject)
            .FirstOrDefaultAsync(t => t.UserId == form.Id);

        if (teacher is null)
        {
            return AccountResult.Fail(T("That teacher no longer exists."));
        }

        teacher.User.FullName = form.FullName.Trim();
        teacher.User.PhoneNumber = form.Phone;
        teacher.Bio = form.Bio;
        teacher.HourlyRate = form.HourlyRate;
        teacher.DefaultSessionMinutes = form.DefaultSessionMinutes;
        teacher.MinBookingNoticeHours = form.MinBookingNoticeHours;
        teacher.CancellationCutoffHours = form.CancellationCutoffHours;
        teacher.IsAcceptingBookings = form.IsAcceptingBookings;
        teacher.AutoApproveBookings = form.AutoApproveBookings;

        var emailError = await accounts.UpdateEmailAsync(teacher.User, form.Email);
        if (emailError is not null)
        {
            return AccountResult.Fail(emailError);
        }

        shared.SyncSubjects(teacher, form.SubjectIds);

        await db.SaveChangesAsync();
        return AccountResult.Ok();
    }
}
