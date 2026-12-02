namespace EduTracking.Application.Accounts;

/// <summary>The "Registration" configuration section: whether people may sign up on their own.</summary>
public class RegistrationOptions
{
    public const string Section = "Registration";

    /// <summary>When false, only admins create accounts and the sign-up pages are closed.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>When true, self-registered accounts cannot sign in until an admin approves them.</summary>
    public bool RequireApproval { get; set; }

    /// <summary>Sign-ups allowed from one IP address per window, to slow down automated sign-ups.</summary>
    public int PermitLimit { get; set; } = 5;

    public int WindowMinutes { get; set; } = 10;
}
