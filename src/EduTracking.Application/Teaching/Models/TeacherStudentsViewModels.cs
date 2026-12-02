using EduTracking.Application.Students;
using EduTracking.Domain;

namespace EduTracking.Application.Teaching;

/// <summary>"Students": everyone who has been in one of the teacher's classes.</summary>
public class TeacherStudentsViewModel
{
    public string CurrentUserName { get; init; } = "Teacher";
    public string? Subjects { get; init; }
    public string? Search { get; init; }
    public IReadOnlyList<TeacherStudentRow> Students { get; init; } = [];

    public int CurrentCount => Students.Count(s => s.IsCurrent);
}

/// <summary>Figures count only this teacher's meetings and exams.</summary>
public record TeacherStudentRow(
    Guid StudentId,
    string Name,
    GradeLevel Grade,
    IReadOnlyList<string> CurrentClasses,
    SubjectAttendanceRow Attendance,
    decimal? ExamAveragePercent,
    int ExamsMarked)
{
    public bool IsCurrent => CurrentClasses.Count > 0;
}

public class TeacherStudentDetailViewModel
{
    public string CurrentUserName { get; init; } = "Teacher";
    public string? Subjects { get; init; }
    public string ZoneName { get; init; } = "";

    public Guid StudentId { get; init; }
    public string Name { get; init; } = "";
    public GradeLevel Grade { get; init; }
    public string? School { get; init; }
    public IReadOnlyList<string> Guardians { get; init; } = [];

    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public IReadOnlyList<StudentClassLine> Classes { get; init; } = [];
    public IReadOnlyList<StudentMeetingLine> RecentMeetings { get; init; } = [];
    public IReadOnlyList<StudentExamLine> Exams { get; init; } = [];
}

public record StudentClassLine(int GroupId, string Name, string Subject, MemberStatus Status, DateTime JoinedAtUtc, SubjectAttendanceRow Attendance);

public record StudentMeetingLine(long SessionId, string ClassName, DateOnly Date, TimeOnly Start, AttendanceStatus Attendance, byte? Rating, string? Comment);

public record StudentExamLine(int ExamId, string Title, DateTime? WhenLocal, decimal? Score, decimal TotalMarks, decimal PassMarks, string? Grade, bool Released)
{
    public decimal? Percent => Score is { } s && TotalMarks > 0 ? Math.Round(s / TotalMarks * 100, 1) : null;
}
