using EduTracking.Domain;
using EduTracking.Domain.Common;

namespace EduTracking.Application.Teaching;

/// <summary>One class: who is in it, who is asking to be, and every meeting it produced.</summary>
public class GroupDetailViewModel
{
    public string CurrentUserName { get; init; } = "Teacher";
    public string? Subjects { get; init; }

    public int Id { get; init; }
    public string Subject { get; init; } = "";
    public string? Title { get; init; }
    public GradeLevel GradeLevel { get; init; }
    public ClassKind Kind { get; init; }
    public int Members { get; init; }
    public int MaxStudents { get; init; }
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public bool RepeatsWeekly { get; init; }
    public bool IsOpenForEnrollment { get; init; }

    /// <summary>A private session a student or parent booked in a free slot.</summary>
    public bool IsPrivate { get; init; }

    /// <summary>Students invited to a private session who have not answered yet.</summary>
    public int InvitedCount { get; init; }

    public IReadOnlyList<string> Schedule { get; init; } = [];
    public IReadOnlyList<GroupMemberRow> Roster { get; init; } = [];
    public IReadOnlyList<JoinRequestRow> PendingRequests { get; init; } = [];
    public IReadOnlyList<OccurrenceRow> Occurrences { get; init; } = [];

    public string Name => string.IsNullOrWhiteSpace(Title) ? Subject : Title;
    public string Detail => IsPrivate ? T("{0} - Private session", Ui.GradeLabel(GradeLevel)) : $"{Ui.GradeLabel(GradeLevel)} - {Ui.KindLabel(Kind)}";
    public string Seats => $"{Members}/{MaxStudents}";
    public bool IsFull => Members >= MaxStudents;
}

public record GroupMemberRow(Guid StudentId, string Name, GradeLevel Grade, MemberStatus Status, DateTime JoinedAtUtc)
{
    public bool IsActive => Status == MemberStatus.Active;
}

public record JoinRequestRow(long Id, string StudentName, GradeLevel Grade, DateTime RequestedAtUtc, string? Message)
{
    /// <summary>Set when someone other than the student (a parent) sent the request.</summary>
    public string? RequestedByName { get; init; }

    /// <summary>True when <see cref="RequestedByName"/> is the student's parent, not a friend who invited them.</summary>
    public bool RequestedByParent { get; init; }
}

public record OccurrenceRow(long SlotId, DateOnly Date, TimeOnly Start, TimeOnly End, SlotStatus Status, bool HasAttendance)
{
    /// <summary>The meeting behind the slot, for the link to its page.</summary>
    public long SessionId { get; init; }
    public SessionStatus SessionStatus { get; init; } = SessionStatus.Scheduled;

    public string TimeLabel => $"{Start:HH\\:mm} - {End:HH\\:mm}";
    public bool CanCancel => Status != SlotStatus.Unavailable && !HasAttendance;
    public bool IsCancelled => SessionStatus is SessionStatus.CancelledByTeacher or SessionStatus.Cancelled;

    public (string Tone, string Label) Badge =>
        IsCancelled ? ("red", T("Cancelled"))
        : SessionStatus == SessionStatus.Completed ? ("blue", T("Completed"))
        : Status == SlotStatus.Unavailable ? ("gray", T("Closed"))
        : ("green", T("Scheduled"));
}
