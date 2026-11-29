using EduTracking.Domain.Common;
using EduTracking.Domain.Courses.Events;
using EduTracking.Domain.Students;

namespace EduTracking.Domain.Courses;

/// <summary>
/// Aggregate root: a course and its enrollments. All enrollment changes go through the course,
/// so rules such as capacity and "one active enrollment per student" always hold.
/// </summary>
public sealed class Course : AggregateRoot<CourseId>
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 2000;
    public const int MaxCapacity = 1000;

    private readonly List<Enrollment> _enrollments = [];

    public CourseCode Code { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public int Capacity { get; private set; }
    public bool IsArchived { get; private set; }

    public IReadOnlyCollection<Enrollment> Enrollments => _enrollments.AsReadOnly();

    public int ActiveEnrollmentCount => _enrollments.Count(e => e.IsActive);

    public int AvailableSeats => Capacity - ActiveEnrollmentCount;

    private Course() { } // EF Core

    private Course(CourseId id, CourseCode code, string title, string? description, int capacity) : base(id)
    {
        Code = code;
        Title = title;
        Description = description;
        Capacity = capacity;
    }

    public static Course Create(CourseCode code, string title, string? description, int capacity)
    {
        ValidateCapacity(capacity);
        return new Course(CourseId.New(), code, Guard.NotBlank(title, "Title", TitleMaxLength),
            NormaliseDescription(description), capacity);
    }

    public void UpdateDetails(string title, string? description, int capacity)
    {
        ValidateCapacity(capacity);
        if (capacity < ActiveEnrollmentCount)
            throw new DomainException(
                $"Capacity cannot be lower than the {ActiveEnrollmentCount} students currently enrolled.");

        Title = Guard.NotBlank(title, "Title", TitleMaxLength);
        Description = NormaliseDescription(description);
        Capacity = capacity;
    }

    public void Archive()
    {
        if (IsArchived)
            throw new DomainException("Course is already archived.");
        if (ActiveEnrollmentCount > 0)
            throw new DomainException("A course with active enrollments cannot be archived.");
        IsArchived = true;
    }

    public Enrollment Enroll(Student student, DateTime nowUtc)
    {
        if (IsArchived)
            throw new DomainException("Cannot enroll in an archived course.");
        if (!student.IsActive)
            throw new DomainException("Inactive students cannot enroll.");
        if (_enrollments.Any(e => e.StudentId == student.Id && e.IsActive))
            throw new DomainException($"{student.Name} is already enrolled in {Code}.");
        if (AvailableSeats <= 0)
            throw new DomainException($"{Code} is full.");

        var enrollment = new Enrollment(Id, student.Id, nowUtc);
        _enrollments.Add(enrollment);
        Raise(new StudentEnrolled(Id, student.Id, nowUtc));
        return enrollment;
    }

    public void RecordProgress(StudentId studentId, int percent) =>
        ActiveEnrollmentOf(studentId).RecordProgress(percent);

    public void CompleteEnrollment(StudentId studentId, Grade grade, DateTime nowUtc)
    {
        ActiveEnrollmentOf(studentId).Complete(grade, nowUtc);
        Raise(new EnrollmentCompleted(Id, studentId, grade.Score, grade.Letter, nowUtc));
    }

    public void Withdraw(StudentId studentId, DateTime nowUtc)
    {
        ActiveEnrollmentOf(studentId).Withdraw(nowUtc);
        Raise(new StudentWithdrawn(Id, studentId, nowUtc));
    }

    private Enrollment ActiveEnrollmentOf(StudentId studentId) =>
        _enrollments.SingleOrDefault(e => e.StudentId == studentId && e.IsActive)
        ?? throw new DomainException("The student has no active enrollment in this course.");

    private static void ValidateCapacity(int capacity)
    {
        if (capacity is < 1 or > MaxCapacity)
            throw new DomainException($"Capacity must be between 1 and {MaxCapacity}.");
    }

    private static string? NormaliseDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return null;

        var trimmed = description.Trim();
        return trimmed.Length <= DescriptionMaxLength
            ? trimmed
            : throw new DomainException($"Description must be at most {DescriptionMaxLength} characters.");
    }
}
