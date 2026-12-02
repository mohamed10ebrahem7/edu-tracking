using System.ComponentModel.DataAnnotations;
using EduTracking.Domain;

namespace EduTracking.Application.Accounts;

/// <summary>What everyone signing up provides.</summary>
public abstract class RegistrationForm
{
    [Required, StringLength(200)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 3)]
    [RegularExpression(@"^[a-zA-Z0-9._\-]+$", ErrorMessage = "Use letters, digits or . _ - only.")]
    [Display(Name = "Username")]
    public string UserName { get; set; } = "";

    [Phone, StringLength(30)]
    public string? Phone { get; set; }

    [Required, StringLength(100, MinimumLength = 8, ErrorMessage = "The password must be at least 8 characters.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "The two passwords do not match.")]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = "";

    [Display(Name = "Time zone")]
    public string TimeZoneId { get; set; } = TimeZoneChoices.Default;

    public abstract string? EmailAddress { get; }
}

public class StudentRegistrationForm : RegistrationForm
{
    [EmailAddress, StringLength(256)]
    [Display(Name = "Email (optional)")]
    public string? Email { get; set; }

    [Display(Name = "Grade")]
    public GradeLevel GradeLevel { get; set; } = GradeLevel.Grade7;

    [StringLength(200)]
    [Display(Name = "School (optional)")]
    public string? School { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Date of birth (optional)")]
    public DateOnly? DateOfBirth { get; set; }

    public override string? EmailAddress => Email;
}

public class ParentRegistrationForm : RegistrationForm
{
    [Required(ErrorMessage = "Parents need an email so the school can reach them.")]
    [EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    public override string? EmailAddress => Email;
}

/// <summary>A parent creating their child's account. The child signs in with this username and password.</summary>
public class ChildAccountForm : RegistrationForm
{
    [Display(Name = "Grade")]
    public GradeLevel GradeLevel { get; set; } = GradeLevel.Grade7;

    [StringLength(200)]
    [Display(Name = "School (optional)")]
    public string? School { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Date of birth (optional)")]
    public DateOnly? DateOfBirth { get; set; }

    [Required, StringLength(50)]
    [Display(Name = "You are their")]
    public string Relationship { get; set; } = "Mother";

    /// <summary>Children usually have no mailbox of their own; contact goes through the parent.</summary>
    public override string? EmailAddress => null;
}

/// <summary>The outcome of a sign-up: the new account, and whether it may sign in yet.</summary>
public record RegistrationResult(bool Succeeded, string? Error, Guid UserId, bool AwaitingApproval)
{
    public static RegistrationResult Fail(string error) => new(false, error, Guid.Empty, false);
}
