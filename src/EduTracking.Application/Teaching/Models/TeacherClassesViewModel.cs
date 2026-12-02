using EduTracking.Domain;

namespace EduTracking.Application.Teaching;

/// <summary>"My Classes": every class the teacher runs, and the meetings still waiting on them.</summary>
public class TeacherClassesViewModel
{
    public string CurrentUserName { get; init; } = "Teacher";
    public string? Subjects { get; init; }
    public string ZoneName { get; init; } = "";

    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public IReadOnlyList<TeacherClassRow> Current { get; init; } = [];
    public IReadOnlyList<TeacherClassRow> Finished { get; init; } = [];
    public IReadOnlyList<NeedsAttentionRow> NeedsAttention { get; init; } = [];
}

public record TeacherClassRow(
    int Id,
    string Name,
    string Subject,
    GradeLevel GradeLevel,
    ClassKind Kind,
    int Members,
    int MaxStudents,
    bool IsOpenForEnrollment,
    DateOnly StartDate,
    DateOnly EndDate,
    int PendingRequests,
    DateTime? NextMeetingLocal,
    int MeetingsLeft)
{
    /// <summary>A private session a student or parent booked in a free slot.</summary>
    public bool IsPrivate { get; init; }

    public string Detail => IsPrivate ? $"{Ui.GradeLabel(GradeLevel)} - {T("Private")}" : $"{Ui.GradeLabel(GradeLevel)} - {Ui.KindLabel(Kind)}";
    public bool IsFull => Members >= MaxStudents;
}

/// <summary>A past meeting with students that is missing attendance, a report, or both.</summary>
public record NeedsAttentionRow(
    long SessionId,
    int GroupId,
    string ClassName,
    DateOnly Date,
    TimeOnly Start,
    bool MissingAttendance,
    bool MissingReport)
{
    public string Missing => (MissingAttendance, MissingReport) switch
    {
        (true, true) => T("Attendance and report"),
        (true, false) => T("Attendance"),
        _ => T("Report")
    };
}
