namespace EduTracking.Application.Accounts;

/// <summary>Extra claims stamped into the sign-in cookie.</summary>
public static class AccountClaims
{
    /// <summary>
    /// Present while the account still has the temporary password an admin gave it. The web
    /// layer sends such a user to the change-password page before anything else.
    /// </summary>
    public const string MustChangePassword = "edutrack:must_change_password";

    /// <summary>The person's full name, shown in the panel's top bar instead of the username.</summary>
    public const string FullName = "edutrack:full_name";
}
