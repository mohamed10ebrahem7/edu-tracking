namespace EduTracking.Domain.Students;

/// <summary>Strongly typed identifier so a student id cannot be confused with any other id.</summary>
public readonly record struct StudentId(Guid Value)
{
    public static StudentId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
