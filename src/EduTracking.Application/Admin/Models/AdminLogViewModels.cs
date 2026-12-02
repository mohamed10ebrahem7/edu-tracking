namespace EduTracking.Application.Admin;

/// <summary>Settings &gt; Activity Log: the full activity feed, newest first.</summary>
public class AdminActivityLogViewModel
{
    public const int PageSize = 25;

    public string CurrentUserName { get; init; } = "Admin";
    public string ZoneName { get; init; } = "";
    public ActivityKind? Kind { get; init; }
    public int Page { get; init; } = 1;
    public bool HasMore { get; init; }
    public IReadOnlyList<ActivityLogRow> Entries { get; init; } = [];
}

public record ActivityLogRow(DateTime WhenLocal, string TimeAgo, ActivityEntry Entry);

/// <summary>Settings &gt; Roles: the four fixed roles and who holds them.</summary>
public class AdminRolesViewModel
{
    public string CurrentUserName { get; init; } = "Admin";
    public IReadOnlyList<RoleRow> Roles { get; init; } = [];
}

public record RoleRow(string Name, string Tone, string ListAction, int Total, int Active, int Pending, int Inactive, IReadOnlyList<string> CanDo);
