namespace EduTracking.Application.Admin;

/// <summary>Management &gt; Sessions: every meeting, one week at a time, or all that need attention.</summary>
public class AdminSessionsViewModel
{
    public const string Upcoming = "Upcoming";
    public const string NeedsAttention = "NeedsAttention";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public static readonly (string Value, string Label)[] Statuses =
        [(Upcoming, N("Upcoming")), (NeedsAttention, N("Needs attention")), (Completed, N("Completed")), (Cancelled, N("Cancelled"))];

    /// <summary>How many "needs attention" meetings are listed at most, newest first.</summary>
    public const int AttentionLimit = 100;

    public string CurrentUserName { get; init; } = "Admin";
    public string ZoneName { get; init; } = "";

    public DateOnly WeekStart { get; init; }
    public DateOnly WeekEnd { get; init; }
    public DateOnly ThisWeekStart { get; init; }
    public bool IsCurrentWeek => WeekStart == ThisWeekStart;

    public Guid? TeacherId { get; init; }
    public string? Status { get; init; }
    public IReadOnlyList<PersonOption> Teachers { get; init; } = [];

    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public IReadOnlyList<AdminMeetingRow> Meetings { get; init; } = [];

    /// <summary>"Needs attention" lists every such meeting rather than one week.</summary>
    public bool IsAttentionList => Status == NeedsAttention;

    public string WeekLabel => WeekStart.Month == WeekEnd.Month
        ? $"{WeekStart:MMM d} - {WeekEnd:d, yyyy}"
        : $"{WeekStart:MMM d} - {WeekEnd:MMM d, yyyy}";
}
