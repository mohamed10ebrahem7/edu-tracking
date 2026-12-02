using Microsoft.AspNetCore.Identity;

namespace EduTracking.Application.Localization;

/// <summary>ASP.NET Identity's messages (password rules, taken usernames) in the current language.</summary>
public sealed class LocalizedIdentityErrors : IdentityErrorDescriber
{
    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };

    public override IdentityError DefaultError() => Error(nameof(DefaultError), T("Something went wrong. Try again."));
    public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), T("Someone else changed this at the same time. Reload and try again."));
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), T("The current password is not correct."));
    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), T("This link is no longer valid."));
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), T("Use letters, digits or . _ - only."));
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), T("Enter a valid email address."));
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), T("That username is already taken. Try another one."));
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), T("That email is already used by another account."));
    public override IdentityError UserAlreadyHasPassword() => Error(nameof(UserAlreadyHasPassword), T("This account already has a password."));
    public override IdentityError UserAlreadyInRole(string role) => Error(nameof(UserAlreadyInRole), T("This account already has that role."));
    public override IdentityError UserNotInRole(string role) => Error(nameof(UserNotInRole), T("This account does not have that role."));
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), T("The password must be at least {0} characters.", length));
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Error(nameof(PasswordRequiresUniqueChars), T("The password needs at least {0} different characters.", uniqueChars));
    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), T("The password needs a symbol, such as ! or #."));
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), T("The password needs a digit (0-9)."));
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), T("The password needs a lower-case letter (a-z)."));
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), T("The password needs an upper-case letter (A-Z)."));
}
