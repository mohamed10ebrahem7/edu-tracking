using System.ComponentModel.DataAnnotations;

namespace EduTracking.Application.Admin;

/// <summary>Management &gt; Subjects: every subject with what uses it.</summary>
public class AdminSubjectsViewModel
{
    public string CurrentUserName { get; init; } = "Admin";

    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public IReadOnlyList<AdminSubjectRow> Subjects { get; init; } = [];

    public string? Search { get; init; }

    /// <summary>"Active", "Inactive" or null for all.</summary>
    public string? Status { get; init; }

    public static readonly string[] Statuses = [AccountStatus.Active, AccountStatus.Inactive];
}

public record AdminSubjectRow(
    int Id,
    string Name,
    string? NameAr,
    string Code,
    string? Description,
    bool IsActive,
    int Teachers,
    int Classes,
    int Exams)
{
    /// <summary>Only a subject nothing points at can be deleted; others are deactivated instead.</summary>
    public bool CanDelete { get; init; }
}

/// <summary>Create and edit form for a subject. <see cref="Id"/> is null when creating.</summary>
public class SubjectFormViewModel
{
    public int? Id { get; set; }

    public bool IsEdit => Id.HasValue;

    [Required]
    [StringLength(100)]
    [Display(Name = "English name")]
    public string Name { get; set; } = "";

    [Required]
    [StringLength(100)]
    [Display(Name = "Arabic name")]
    public string NameAr { get; set; } = "";

    /// <summary>A short code such as MATH; stored upper-case.</summary>
    [Required]
    [StringLength(20)]
    [RegularExpression(@"^[A-Za-z0-9_\-]+$", ErrorMessage = "Use English letters, digits, _ or - only.")]
    [Display(Name = "Code")]
    public string Code { get; set; } = "";

    [StringLength(500)]
    [Display(Name = "Description")]
    public string? Description { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}

public record SubjectResult(bool Succeeded, string? Error = null)
{
    public static SubjectResult Ok() => new(true);
    public static SubjectResult Fail(string error) => new(false, error);
}
