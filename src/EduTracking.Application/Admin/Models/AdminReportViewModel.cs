using EduTracking.Application.Students;

namespace EduTracking.Application.Admin;

/// <summary>Management &gt; Reports: institution figures over a date range.</summary>
public class AdminReportViewModel
{
    public const int DefaultDays = 30;
    public const int MaxDays = 366;

    public string CurrentUserName { get; init; } = "Admin";
    public string ZoneName { get; init; } = "";
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public string? Notice { get; init; }

    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public IReadOnlyList<SubjectAttendanceRow> BySubject { get; init; } = [];
    public IReadOnlyList<SubjectAttendanceRow> ByGrade { get; init; } = [];
    public IReadOnlyList<TeacherReportRow> ByTeacher { get; init; } = [];
    public IReadOnlyList<ExamSubjectRow> Exams { get; init; } = [];
    public IReadOnlyList<ClassFillRow> ClassFill { get; init; } = [];
}

/// <summary>A teacher's attendance figures, and how many of their held meetings are fully written up.</summary>
public record TeacherReportRow(Guid TeacherId, SubjectAttendanceRow Attendance, int MeetingsHeld, int WrittenUp)
{
    public decimal? WriteUpRate => MeetingsHeld == 0 ? null : Math.Round(WrittenUp * 100m / MeetingsHeld, 0);
}

public record ExamSubjectRow(string Subject, int Exams, int Marked, decimal? AveragePercent, decimal? PassRate);

public record ClassFillRow(int Id, string Name, string Teacher, int Members, int MaxStudents, int Pending)
{
    public decimal FillPercent => MaxStudents == 0 ? 0 : Math.Round(Members * 100m / MaxStudents, 0);
}
