using EduTracking.Domain.Identity;

namespace EduTracking.Application.Admin;

/// <summary>Everything the admin dashboard renders, all of it read from the database.</summary>
public class AdminDashboardViewModel
{
    public string CurrentUserName { get; init; } = "Admin";
    public string ZoneName { get; init; } = "";

    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public UserDistribution Distribution { get; init; } = new();
    public IReadOnlyList<ActivityItem> RecentActivities { get; init; } = [];
    public IReadOnlyList<OverviewItem> SystemOverview { get; init; } = [];
    public IReadOnlyList<RecentUser> RecentUsers { get; init; } = [];
    public IReadOnlyList<QuickAction> QuickActions { get; init; } = [];

    /// <summary>The role tab selected on "Recent Users"; null for all.</summary>
    public string? RecentUsersRole { get; init; }
}

public record DistributionSlice(string Label, int Count, string Tone);

/// <summary>One line of the activity feed. <paramref name="Link"/> is an app-relative URL, if any.</summary>
public record ActivityItem(string Title, string TimeAgo, string Icon, string Tone, string? Link = null);

/// <summary>A headline figure in "System Overview"; <paramref name="Link"/> is an app-relative URL to open.</summary>
public record OverviewItem(string Title, string Detail, string Badge, string Tone, string Icon, string? Link = null);

public record RecentUser(Guid Id, string Name, string Role, string? Email, string Status, string JoinedDate)
{
    /// <summary>The Admin action that edits this kind of account.</summary>
    public string EditAction => Role switch
    {
        AppRoles.Teacher => "EditTeacher",
        AppRoles.Student => "EditStudent",
        AppRoles.Parent => "EditParent",
        _ => "EditAdmin"
    };
}

/// <summary>A shortcut on the dashboard; <paramref name="Action"/> is an Admin action.</summary>
public record QuickAction(string Label, string Icon, string Tone, string Action);

public class UserDistribution
{
    public IReadOnlyList<DistributionSlice> Slices { get; init; } = [];

    /// <summary>
    /// Headline figure shown in the middle of the ring. It can legitimately differ from
    /// the sum of the slices (a user may hold no role), so percentages are measured
    /// against it while the arcs stay proportional to the slices.
    /// </summary>
    public int? Total { get; init; }

    public int DisplayTotal => Total ?? SliceSum;

    public int SliceSum => Slices.Sum(s => s.Count);

    public double PercentageOf(DistributionSlice slice) =>
        DisplayTotal == 0 ? 0 : Math.Round(slice.Count * 100.0 / DisplayTotal, 1);

    /// <summary>Share of the ring this slice occupies, so the ring always closes.</summary>
    public double ArcFractionOf(DistributionSlice slice) =>
        SliceSum == 0 ? 0 : slice.Count / (double)SliceSum;
}
