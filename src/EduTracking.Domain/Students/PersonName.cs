using EduTracking.Domain.Common;

namespace EduTracking.Domain.Students;

/// <summary>Value object: a person's first and last name.</summary>
public sealed record PersonName
{
    public const int MaxLength = 100;

    public string FirstName { get; }
    public string LastName { get; }

    private PersonName(string firstName, string lastName)
    {
        FirstName = firstName;
        LastName = lastName;
    }

    public static PersonName Create(string? firstName, string? lastName) =>
        new(Guard.NotBlank(firstName, "First name", MaxLength),
            Guard.NotBlank(lastName, "Last name", MaxLength));

    public string FullName => $"{FirstName} {LastName}";

    public override string ToString() => FullName;
}
