using System.ComponentModel.DataAnnotations;

namespace EduTracking.Web.Models.Students;

/// <summary>Form input for creating or editing a student. Business rules are enforced again by the domain.</summary>
public sealed class StudentFormViewModel
{
    public Guid? Id { get; set; }

    [Required, StringLength(100), Display(Name = "First name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(100), Display(Name = "Last name")]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;
}
