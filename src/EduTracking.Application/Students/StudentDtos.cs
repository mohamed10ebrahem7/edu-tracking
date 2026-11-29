namespace EduTracking.Application.Students;

public sealed record StudentSummaryDto(Guid Id, string FullName, string Email, bool IsActive, DateTime RegisteredOnUtc);

public sealed record StudentEnrollmentDto(
    Guid CourseId,
    string CourseCode,
    string CourseTitle,
    string Status,
    int ProgressPercent,
    decimal? Score,
    string? LetterGrade,
    DateTime EnrolledOnUtc);

public sealed record StudentDetailsDto(
    Guid Id,
    string FirstName,
    string LastName,
    string FullName,
    string Email,
    bool IsActive,
    DateTime RegisteredOnUtc,
    IReadOnlyList<StudentEnrollmentDto> Enrollments)
{
    public decimal? AverageScore => Enrollments.Any(e => e.Score.HasValue)
        ? decimal.Round(Enrollments.Where(e => e.Score.HasValue).Average(e => e.Score!.Value), 2)
        : null;
}

public sealed record RegisterStudentCommand(string FirstName, string LastName, string Email);

public sealed record UpdateStudentCommand(Guid Id, string FirstName, string LastName, string Email);
