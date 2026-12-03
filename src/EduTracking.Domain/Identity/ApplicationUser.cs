using EduTracking.Domain.Common;
using Microsoft.AspNetCore.Identity;

namespace EduTracking.Domain.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    private string fullName = null!;

    public string FullName
    {
        get => fullName;
        set
        {
            fullName = value;
            SearchName = SearchText.Normalize(value);
        }
    }

    /// <summary>
    /// <see cref="FullName"/> folded with <see cref="SearchText.Normalize"/>; kept in step by the
    /// setter and used by the admin and class searches.
    /// </summary>
    public string SearchName { get; private set; } = "";

    /// <summary>
    /// IANA time zone id used to render UTC schedule times for this user.
    /// </summary>
    public string TimeZoneId { get; set; } = "Africa/Cairo";

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Set when an admin creates the account with a temporary password.
    /// </summary>
    public bool MustChangePassword { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    /// <summary>The person signed up on their own (or a parent signed up a child), rather than an admin.</summary>
    public bool IsSelfRegistered { get; set; }

    /// <summary>
    /// A self-registered account waiting for an admin, when the school requires approval. Such an
    /// account is also inactive; approving clears this and activates it.
    /// </summary>
    public bool AwaitingApproval { get; set; }

    public Student? Student { get; set; }
    public Teacher? Teacher { get; set; }
    public Parent? Parent { get; set; }
}
