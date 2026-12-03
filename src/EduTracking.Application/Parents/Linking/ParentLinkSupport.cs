using Microsoft.Extensions.Options;

namespace EduTracking.Application.Parents;

/// <summary>
/// Lets a parent link to a child who already has an account, with the child's consent: the
/// student creates a short one-time code and gives it to the parent, who enters it with the
/// child's username. Without the code, a parent cannot attach themselves to any student.
/// </summary>
public sealed class ParentLinkSupport(IOptions<RegistrationOptions> options)
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromHours(48);

    /// <summary>The same message for every failure, so the form reveals nothing about which usernames exist.</summary>
    public const string NoMatch = "That username and code do not match, or the code has expired. Ask your child for a new code.";

    // Letters and digits that cannot be mistaken for one another when read out.
    internal const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public bool Enabled => options.Value.Enabled;

    /// <summary>Accepts the code as typed: any case, with or without spaces and dashes.</summary>
    internal static string Normalise(string? code) =>
        new string((code ?? "").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
}
