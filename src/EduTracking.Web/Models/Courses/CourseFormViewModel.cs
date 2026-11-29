using System.ComponentModel.DataAnnotations;

namespace EduTracking.Web.Models.Courses;

public sealed class CourseFormViewModel
{
    public Guid? Id { get; set; }

    [Required, StringLength(20), RegularExpression("^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$",
        ErrorMessage = "Use letters, digits and dashes only, e.g. CS-101.")]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000), DataType(DataType.MultilineText)]
    public string? Description { get; set; }

    [Range(1, 1000)]
    public int Capacity { get; set; } = 30;
}
