namespace EduTracking.Application.Localization;

/// <summary>
/// English values that are constants or enum names (so they cannot be wrapped in N where
/// they are declared) but are shown to people through T. Listing them here lets the
/// translation tools and tests find them.
/// </summary>
internal static class StoredTexts
{
    public static readonly string[] All =
    [
        // AccountStatus
        N("Active"), N("Pending"), N("Inactive"), N("Awaiting approval"),
        // ClassFilter statuses
        N("Running"), N("Finished"), N("Full"), N("Closed"),
        // ActivityKind
        N("Accounts"), N("Requests"), N("Classes"), N("Meetings"), N("Exams")
    ];
}
