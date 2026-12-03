using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Identity;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Accounts;

/// <summary>
/// A parent creates their child's student account, which is linked to them straight away,
/// with the parent as the child's primary contact.
/// </summary>
public sealed record AddChildAccountCommand(Guid ParentId, ChildAccountForm Form) : ICommand<RegistrationResult>;

internal sealed class AddChildAccountCommandHandler(IApplicationDbContext db, AccountManager accounts, RegistrationSupport shared) : ICommandHandler<AddChildAccountCommand, RegistrationResult>
{
    public Task<RegistrationResult> Handle(AddChildAccountCommand request, CancellationToken cancellationToken)
    {
        var parentId = request.ParentId;
        var form = request.Form;
        return accounts.InTransactionAsync(async () =>
        {
            if (shared.Check(form) is { } invalid)
            {
                return RegistrationResult.Fail(invalid);
            }

            if (!await db.Parents.AnyAsync(p => p.UserId == parentId && p.User.IsActive))
            {
                return RegistrationResult.Fail(T("Your parent profile could not be found."));
            }

            if (!Admin.ParentRelationship.All.Contains(form.Relationship))
            {
                return RegistrationResult.Fail(T("Pick how you are related to the child."));
            }

            if (form.DateOfBirth is { } born && (born > DateOnly.FromDateTime(DateTime.UtcNow) || born.Year < 1900))
            {
                return RegistrationResult.Fail(T("Enter a real date of birth, or leave it empty."));
            }

            var (child, error) = await shared.CreateAsync(form, AppRoles.Student);
            if (child is null)
            {
                return RegistrationResult.Fail(error!);
            }

            db.Students.Add(new Student
            {
                UserId = child.Id,
                GradeLevel = form.GradeLevel,
                School = RegistrationSupport.Clean(form.School),
                DateOfBirth = form.DateOfBirth
            });
            db.ParentStudents.Add(new ParentStudent
            {
                ParentId = parentId,
                StudentId = child.Id,
                Relationship = form.Relationship,
                IsPrimaryContact = true
            });
            await db.SaveChangesAsync();

            return new RegistrationResult(true, null, child.Id, child.AwaitingApproval);
        }, r => r.Succeeded);
    }
}
