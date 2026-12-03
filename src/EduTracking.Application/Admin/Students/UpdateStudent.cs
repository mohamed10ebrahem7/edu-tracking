using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record UpdateStudentCommand(StudentFormViewModel Form) : ICommand<AccountResult>;

internal sealed class UpdateStudentCommandHandler(IApplicationDbContext db, AccountManager accounts, StudentAdminSupport shared) : ICommandHandler<UpdateStudentCommand, AccountResult>
{
    public async Task<AccountResult> Handle(UpdateStudentCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;

        var student = await db.Students
            .Include(s => s.User)
            .Include(s => s.Parents)
            .FirstOrDefaultAsync(s => s.UserId == form.Id);

        if (student is null)
        {
            return AccountResult.Fail(T("That student no longer exists."));
        }

        student.User.FullName = form.FullName.Trim();
        student.User.PhoneNumber = form.Phone;
        student.GradeLevel = form.GradeLevel;
        student.DateOfBirth = form.DateOfBirth;
        student.School = form.School;
        student.Notes = form.Notes;

        var emailError = await accounts.UpdateEmailAsync(student.User, form.Email);
        if (emailError is not null)
        {
            return AccountResult.Fail(emailError);
        }

        shared.SyncGuardians(student, form.ParentIds);

        await db.SaveChangesAsync();
        return AccountResult.Ok();
    }
}
