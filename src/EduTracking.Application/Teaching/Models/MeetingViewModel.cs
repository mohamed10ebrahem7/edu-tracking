using EduTracking.Domain;

namespace EduTracking.Application.Teaching;

/// <summary>One meeting of a class, as its teacher sees it.</summary>
public class MeetingViewModel
{
    public string CurrentUserName { get; init; } = "Teacher";
    public string? Subjects { get; init; }

    public long SessionId { get; init; }
    public int GroupId { get; init; }
    public string ClassName { get; init; } = "";
    public string Subject { get; init; } = "";
    public GradeLevel GradeLevel { get; init; }
    public ClassKind Kind { get; init; }
    public DateOnly Date { get; init; }
    public TimeOnly Start { get; init; }
    public TimeOnly End { get; init; }
    public string ZoneName { get; init; } = "";
    public SessionStatus Status { get; init; }
    public string? CancellationReason { get; init; }
    public string? MeetingUrl { get; init; }
    public bool HasStarted { get; init; }
    public bool HasEnded { get; init; }
    public bool HasAttendance { get; init; }

    /// <summary>The students this meeting is for: members of the class at the time it happens.</summary>
    public IReadOnlyList<MeetingStudentRow> Roster { get; init; } = [];

    public string TimeLabel => $"{Start:HH\\:mm} - {End:HH\\:mm}";
    public string Detail => $"{Ui.GradeLabel(GradeLevel)} - {Kind}";
    public bool IsCancelled => Status is SessionStatus.CancelledByTeacher or SessionStatus.Cancelled;

    /// <summary>A meeting can be called off until it has ended, unless attendance is already taken.</summary>
    public bool CanCancel => Status == SessionStatus.Scheduled && !HasEnded && !HasAttendance;

    public bool CanEditLink => !IsCancelled && !HasEnded;

    public (string Tone, string Label) Badge =>
        IsCancelled ? ("red", "Cancelled")
        : Status == SessionStatus.Completed ? ("blue", "Completed")
        : HasEnded ? ("orange", "Attendance not taken")
        : HasStarted ? ("green", "In progress")
        : ("purple", "Upcoming");
}

public record MeetingStudentRow(Guid StudentId, string Name, GradeLevel Grade, MemberStatus? Membership);
