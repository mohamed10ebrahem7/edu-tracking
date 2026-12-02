using EduTracking.Domain;

namespace EduTracking.Application.Students;

/// <summary>One meeting as the student sees it, in their own time zone.</summary>
public record StudentMeeting(
    long SessionId,
    int GroupId,
    DateOnly Date,
    TimeOnly Start,
    TimeOnly End,
    string ClassName,
    string Subject,
    string Teacher,
    ClassKind Kind,
    SessionStatus Status,
    string? CancellationReason,
    string? MeetingUrl,
    bool IsPast,
    AttendanceStatus? Attendance)
{
    public string TimeLabel => $"{Start:HH\\:mm} - {End:HH\\:mm}";
    public bool IsCancelled => Status is SessionStatus.Cancelled or SessionStatus.CancelledByTeacher;

    public (string Tone, string Label) Badge =>
        IsCancelled ? ("red", T("Cancelled"))
        : !IsPast ? ("purple", T("Upcoming"))
        : Attendance is { } a ? Labels.Attendance(a)
        : ("gray", T("Not marked yet"));
}

public static class Labels
{
    public static (string Tone, string Label) Attendance(AttendanceStatus status) => status switch
    {
        AttendanceStatus.Present => ("green", T("Present")),
        AttendanceStatus.Late => ("orange", T("Late")),
        AttendanceStatus.Absent => ("red", T("Absent")),
        AttendanceStatus.Excused => ("blue", T("Excused")),
        _ => ("gray", T("Not marked yet"))
    };
}

public record StudentScheduleDay(DateOnly Date, bool IsToday, IReadOnlyList<StudentMeeting> Meetings);

/// <summary>"My Schedule": one week of meetings, Monday to Sunday.</summary>
public class StudentWeekViewModel : StudentPageModel
{
    public string ZoneName { get; init; } = "";
    public DateOnly WeekStart { get; init; }
    public DateOnly WeekEnd { get; init; }
    public DateOnly PreviousWeekStart { get; init; }
    public DateOnly NextWeekStart { get; init; }
    public DateOnly ThisWeekStart { get; init; }
    public bool IsCurrentWeek { get; init; }
    public IReadOnlyList<StudentScheduleDay> Days { get; init; } = [];

    public int MeetingCount => Days.Sum(d => d.Meetings.Count(m => !m.IsCancelled));

    public string WeekLabel => WeekStart.Month == WeekEnd.Month
        ? $"{WeekStart:MMM d} - {WeekEnd:d, yyyy}"
        : $"{WeekStart:MMM d} - {WeekEnd:MMM d, yyyy}";
}

/// <summary>A past meeting with everything the teacher recorded about it.</summary>
public record StudentHistoryEntry(
    StudentMeeting Meeting,
    int? MinutesAttended,
    byte? Rating,
    string? TeacherComment,
    string? TopicsCovered,
    string? Homework);

public class StudentHistoryViewModel : StudentPageModel
{
    public const int PageSize = 20;

    public string ZoneName { get; init; } = "";
    public int Page { get; init; }
    public bool HasMore { get; init; }
    public IReadOnlyList<StudentHistoryEntry> Entries { get; init; } = [];
}
