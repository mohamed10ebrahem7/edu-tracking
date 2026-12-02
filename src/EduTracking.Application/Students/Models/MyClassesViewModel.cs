using EduTracking.Domain;

namespace EduTracking.Application.Students;

/// <summary>"My Classes": the classes the student is in, was in, and has asked to join.</summary>
public class MyClassesViewModel : StudentPageModel
{
    public string ZoneName { get; init; } = "";
    public IReadOnlyList<MyClassRow> Current { get; init; } = [];
    public IReadOnlyList<MyClassRow> Past { get; init; } = [];
    public IReadOnlyList<MyRequestRow> Requests { get; init; } = [];

    /// <summary>Private sessions another student invited this student into, waiting for an answer.</summary>
    public IReadOnlyList<InvitationRow> Invitations { get; init; } = [];

    public int PendingCount => Requests.Count(r => r.Status == BookingRequestStatus.Pending);
}

public record MyClassRow(
    int GroupId,
    string Name,
    string Subject,
    string Teacher,
    ClassKind Kind,
    IReadOnlyList<string> WeeklyPattern,
    DateTime? NextMeetingLocal,
    int MeetingsLeft,
    DateOnly EndDate,
    DateTime JoinedAtUtc,
    MemberStatus Status,
    DateTime? EndedAtUtc)
{
    /// <summary>Why a past class is past: the student left, was removed, or it finished.</summary>
    public string PastLabel => Status switch
    {
        MemberStatus.Left => T("You left"),
        MemberStatus.Removed => T("Removed by the teacher"),
        _ => T("Finished")
    };
}

public record MyRequestRow(
    long Id,
    int GroupId,
    string ClassName,
    string Teacher,
    DateTime RequestedAtUtc,
    string? Message,
    BookingRequestStatus Status,
    DateTime? DecidedAtUtc,
    string? TeacherMessage)
{
    /// <summary>The student, or a parent acting for them.</summary>
    public Guid RequestedByUserId { get; init; }

    public bool CanWithdraw => Status == BookingRequestStatus.Pending;

    public (string Tone, string Label) Badge => Status switch
    {
        BookingRequestStatus.Pending => ("orange", T("Waiting for the teacher")),
        BookingRequestStatus.Approved => ("green", T("Approved")),
        BookingRequestStatus.Declined => ("red", T("Declined")),
        BookingRequestStatus.WithdrawnByStudent => ("gray", T("Withdrawn")),
        _ => ("gray", T("Expired"))
    };
}

public record InvitationRow(
    long RequestId,
    int GroupId,
    string ClassName,
    string Teacher,
    string InvitedBy,
    DateTime? StartLocal,
    int Minutes,
    decimal PricePerStudent,
    string? Message);
