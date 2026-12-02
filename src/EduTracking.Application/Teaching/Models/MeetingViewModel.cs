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

    /// <summary>What was taught, shared by the whole class; null until the teacher writes it.</summary>
    public string? TopicsCovered { get; init; }
    public string? Homework { get; init; }
    /// <summary>When the report was last saved, in the teacher's time zone.</summary>
    public DateTime? ReportSavedLocal { get; init; }
    public bool HasReport => TopicsCovered is not null;

    /// <summary>The students this meeting is for: members of the class at the time it happens.</summary>
    public IReadOnlyList<MeetingStudentRow> Roster { get; init; } = [];

    public string TimeLabel => $"{Start:HH\\:mm} - {End:HH\\:mm}";
    public string Detail => $"{Ui.GradeLabel(GradeLevel)} - {Ui.KindLabel(Kind)}";
    public bool IsCancelled => Status is SessionStatus.CancelledByTeacher or SessionStatus.Cancelled;

    /// <summary>A meeting can be called off until it has ended, unless attendance is already taken.</summary>
    public bool CanCancel => Status == SessionStatus.Scheduled && !HasEnded && !HasAttendance;

    public bool CanEditLink => !IsCancelled && !HasEnded;

    /// <summary>Attendance opens once the meeting has started, and stays editable afterwards.</summary>
    public bool CanTakeAttendance => HasStarted && !IsCancelled;

    public int DurationMinutes => (int)(End - Start).TotalMinutes is var m && m > 0 ? m : 0;
    public int MarkedCount => Roster.Count(r => r.IsMarked);

    public (string Tone, string Label) Badge =>
        IsCancelled ? ("red", T("Cancelled"))
        : Status == SessionStatus.Completed ? ("blue", T("Completed"))
        : HasEnded && MarkedCount > 0 ? ("orange", T("Partly marked"))
        : HasEnded ? ("orange", T("Attendance not taken"))
        : HasStarted ? ("green", T("In progress"))
        : ("purple", T("Upcoming"));
}

public record MeetingStudentRow(Guid StudentId, string Name, GradeLevel Grade, MemberStatus? Membership)
{
    public AttendanceStatus Attendance { get; init; } = AttendanceStatus.NotMarked;
    public int? MinutesAttended { get; init; }
    public byte? Rating { get; init; }
    public string? Comment { get; init; }
    public bool VisibleToParent { get; init; } = true;

    public bool IsMarked => Attendance != AttendanceStatus.NotMarked;
}

/// <summary>One student's line of the attendance form.</summary>
public class AttendanceInput
{
    public Guid StudentId { get; set; }
    public AttendanceStatus Attendance { get; set; } = AttendanceStatus.NotMarked;
    public int? MinutesAttended { get; set; }
    public byte? Rating { get; set; }
    public string? Comment { get; set; }
    public bool VisibleToParent { get; set; } = true;
}
