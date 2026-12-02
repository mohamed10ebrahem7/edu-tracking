using EduTracking.Domain;
using EduTracking.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduTracking.Application.Accounts;

/// <summary>
/// Self-service sign-up. Accounts are created through the same <see cref="AccountAdminService"/>
/// path as admin-created ones, then marked self-registered: the person chose their own password,
/// so there is no forced change, and when the school requires approval the account starts
/// inactive and waiting for an admin.
/// </summary>
public class RegistrationService(
    IApplicationDbContext db,
    AccountAdminService accounts,
    IOptions<RegistrationOptions> options)
{
    public RegistrationOptions Options => options.Value;

    public Task<RegistrationResult> RegisterStudentAsync(StudentRegistrationForm form) =>
        accounts.InTransactionAsync(async () =>
        {
            if (Check(form) is { } invalid)
            {
                return RegistrationResult.Fail(invalid);
            }

            if (form.DateOfBirth is { } born && (born > DateOnly.FromDateTime(DateTime.UtcNow) || born.Year < 1900))
            {
                return RegistrationResult.Fail("Enter a real date of birth, or leave it empty.");
            }

            var (user, error) = await CreateAsync(form, AppRoles.Student);
            if (user is null)
            {
                return RegistrationResult.Fail(error!);
            }

            db.Students.Add(new Student
            {
                UserId = user.Id,
                GradeLevel = form.GradeLevel,
                School = Clean(form.School),
                DateOfBirth = form.DateOfBirth
            });
            await db.SaveChangesAsync();

            return new RegistrationResult(true, null, user.Id, user.AwaitingApproval);
        }, r => r.Succeeded);

    public Task<RegistrationResult> RegisterParentAsync(ParentRegistrationForm form) =>
        accounts.InTransactionAsync(async () =>
        {
            if (Check(form) is { } invalid)
            {
                return RegistrationResult.Fail(invalid);
            }

            var (user, error) = await CreateAsync(form, AppRoles.Parent);
            if (user is null)
            {
                return RegistrationResult.Fail(error!);
            }

            db.Parents.Add(new Parent { UserId = user.Id });
            await db.SaveChangesAsync();

            return new RegistrationResult(true, null, user.Id, user.AwaitingApproval);
        }, r => r.Succeeded);

    /// <summary>
    /// A parent creates their child's student account, which is linked to them straight away,
    /// with the parent as the child's primary contact.
    /// </summary>
    public Task<RegistrationResult> AddChildAsync(Guid parentId, ChildAccountForm form) =>
        accounts.InTransactionAsync(async () =>
        {
            if (Check(form) is { } invalid)
            {
                return RegistrationResult.Fail(invalid);
            }

            if (!await db.Parents.AnyAsync(p => p.UserId == parentId && p.User.IsActive))
            {
                return RegistrationResult.Fail("Your parent profile could not be found.");
            }

            if (!Admin.ParentRelationship.All.Contains(form.Relationship))
            {
                return RegistrationResult.Fail("Pick how you are related to the child.");
            }

            if (form.DateOfBirth is { } born && (born > DateOnly.FromDateTime(DateTime.UtcNow) || born.Year < 1900))
            {
                return RegistrationResult.Fail("Enter a real date of birth, or leave it empty.");
            }

            var (child, error) = await CreateAsync(form, AppRoles.Student);
            if (child is null)
            {
                return RegistrationResult.Fail(error!);
            }

            db.Students.Add(new Student
            {
                UserId = child.Id,
                GradeLevel = form.GradeLevel,
                School = Clean(form.School),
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

    // ---------- shared ----------

    /// <summary>Rules beyond the form's own annotations.</summary>
    private string? Check(RegistrationForm form)
    {
        if (!Options.Enabled)
        {
            return "Sign-up is closed. Ask the school to create your account.";
        }

        if (!TimeZoneChoices.IsKnown(form.TimeZoneId))
        {
            return "Pick a time zone from the list.";
        }

        return form switch
        {
            StudentRegistrationForm student when !Enum.IsDefined(student.GradeLevel) => "Pick a grade.",
            ChildAccountForm child when !Enum.IsDefined(child.GradeLevel) => "Pick a grade.",
            _ => null
        };
    }

    /// <summary>Creates the login and role, then applies the self-registration flags.</summary>
    internal async Task<(ApplicationUser? User, string? Error)> CreateAsync(RegistrationForm form, string role)
    {
        var (user, error) = await accounts.CreateUserAsync(
            new NewAccount(form.FullName, form.UserName, Clean(form.EmailAddress), Clean(form.Phone)), role, form.Password);

        if (user is null)
        {
            return (null, Friendly(error));
        }

        user.MustChangePassword = false;
        user.IsSelfRegistered = true;
        user.TimeZoneId = form.TimeZoneId;
        user.AwaitingApproval = Options.RequireApproval;
        user.IsActive = !Options.RequireApproval;
        await db.SaveChangesAsync();

        return (user, null);
    }

    /// <summary>Identity's duplicate-username message names the username; keep it but make it plain.</summary>
    private static string? Friendly(string? error) =>
        error is not null && error.Contains("is already taken", StringComparison.OrdinalIgnoreCase)
            ? "That username is already taken. Try another one."
            : error;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
