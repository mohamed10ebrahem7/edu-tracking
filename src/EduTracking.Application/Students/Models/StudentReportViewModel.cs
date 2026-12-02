using EduTracking.Domain;

namespace EduTracking.Application.Students;

/// <summary>"Reports &amp; Marks": exam results, attendance and the teacher's ratings.</summary>
public class StudentReportViewModel : StudentPageModel
{
    public string ZoneName { get; init; } = "";
    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public IReadOnlyList<ExamResultRow> Results { get; init; } = [];
    public IReadOnlyList<UpcomingExamRow> UpcomingExams { get; init; } = [];
    public IReadOnlyList<SubjectAttendanceRow> AttendanceBySubject { get; init; } = [];
    public SubjectAttendanceRow Overall { get; init; } = new(N("All subjects"), 0, 0, 0, 0, null);
}

public record ExamResultRow(
    string Title,
    string Subject,
    string Teacher,
    ExamMode Mode,
    DateTime? TakenOnLocal,
    decimal Score,
    decimal TotalMarks,
    decimal PassMarks,
    string? Grade,
    string? Feedback)
{
    public decimal Percent => TotalMarks > 0 ? Math.Round(Score / TotalMarks * 100, 1) : 0;
    public bool Passed => Score >= PassMarks;
}

public record UpcomingExamRow(string Title, string Subject, string Teacher, DateTime WhenLocal, int? DurationMinutes, decimal TotalMarks);

/// <summary>
/// Marked meetings only. The attendance rate counts late as attended and leaves excused
/// absences out, so a justified absence does not lower it.
/// </summary>
public record SubjectAttendanceRow(string Subject, int Present, int Late, int Absent, int Excused, decimal? AverageRating)
{
    public int Marked => Present + Late + Absent + Excused;
    public decimal? Rate => Present + Late + Absent == 0 ? null : Math.Round((decimal)(Present + Late) * 100 / (Present + Late + Absent), 0);
}
