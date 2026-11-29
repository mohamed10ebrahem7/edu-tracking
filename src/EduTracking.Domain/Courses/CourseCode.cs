using System.Text.RegularExpressions;
using EduTracking.Domain.Common;

namespace EduTracking.Domain.Courses;

/// <summary>Value object: a short, upper-case course code such as "CS101" or "MATH-201".</summary>
public sealed partial record CourseCode
{
    public const int MaxLength = 20;

    public string Value { get; }

    private CourseCode(string value) => Value = value;

    public static CourseCode Create(string? value)
    {
        var code = Guard.NotBlank(value, "Course code", MaxLength).ToUpperInvariant();

        if (!Pattern().IsMatch(code))
            throw new DomainException("Course code may only contain letters, digits and dashes.");

        return new CourseCode(code);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[A-Z0-9]+(-[A-Z0-9]+)*$")]
    private static partial Regex Pattern();
}
