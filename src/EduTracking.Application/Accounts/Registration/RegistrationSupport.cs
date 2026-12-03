using EduTracking.Domain.Identity;
using Microsoft.Extensions.Options;

namespace EduTracking.Application.Accounts;

/// <summary>
/// Self-service sign-up. Accounts are created through the same <see cref="AccountManager"/>
/// path as admin-created ones, then marked self-registered: the person chose their own password,
/// so there is no forced change, and when the school requires approval the account starts
/// inactive and waiting for an admin.
/// </summary>
public sealed class RegistrationSupport(IApplicationDbContext db, AccountManager accounts, IOptions<RegistrationOptions> options)
{
    public RegistrationOptions Options => options.Value;

    // ---------- shared ----------

    /// <summary>Rules beyond the form's own annotations.</summary>
    internal string? Check(RegistrationForm form)
    {
        if (!Options.Enabled)
        {
            return T("Sign-up is closed. Ask the school to create your account.");
        }

        if (!TimeZoneChoices.IsKnown(form.TimeZoneId))
        {
            return T("Pick a time zone from the list.");
        }

        return form switch
        {
            StudentRegistrationForm student when !Enum.IsDefined(student.GradeLevel) => T("Pick a grade."),
            ChildAccountForm child when !Enum.IsDefined(child.GradeLevel) => T("Pick a grade."),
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
            return (null, error);
        }

        user.MustChangePassword = false;
        user.IsSelfRegistered = true;
        user.TimeZoneId = form.TimeZoneId;
        user.AwaitingApproval = Options.RequireApproval;
        user.IsActive = !Options.RequireApproval;
        await db.SaveChangesAsync();

        return (user, null);
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
