namespace EduTracking.Domain.Courses;

public readonly record struct CourseId(Guid Value)
{
    public static CourseId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}

public readonly record struct EnrollmentId(Guid Value)
{
    public static EnrollmentId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
