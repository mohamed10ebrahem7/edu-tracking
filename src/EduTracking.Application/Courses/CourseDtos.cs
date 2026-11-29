namespace EduTracking.Application.Courses;

public sealed record CourseSummaryDto(
    Guid Id, string Code, string Title, int Capacity, int ActiveEnrollments, bool IsArchived);

public sealed record RosterEntryDto(
    Guid StudentId,
    string StudentName,
    string Status,
    int ProgressPercent,
    decimal? Score,
    string? LetterGrade,
    DateTime EnrolledOnUtc);

public sealed record CourseDetailsDto(
    Guid Id,
    string Code,
    string Title,
    string? Description,
    int Capacity,
    int AvailableSeats,
    bool IsArchived,
    IReadOnlyList<RosterEntryDto> Roster);

public sealed record CreateCourseCommand(string Code, string Title, string? Description, int Capacity);

public sealed record UpdateCourseCommand(Guid Id, string Title, string? Description, int Capacity);

public sealed record EnrollStudentCommand(Guid CourseId, Guid StudentId);

public sealed record RecordProgressCommand(Guid CourseId, Guid StudentId, int ProgressPercent);

public sealed record CompleteEnrollmentCommand(Guid CourseId, Guid StudentId, decimal Score);

public sealed record WithdrawStudentCommand(Guid CourseId, Guid StudentId);
