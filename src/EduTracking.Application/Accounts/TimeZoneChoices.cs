namespace EduTracking.Application.Accounts;

/// <summary>
/// IANA time zones offered on sign-up. IANA ids work on Linux and on Windows (.NET converts
/// them), and they are what <see cref="Domain.Common.WallClock"/> expects.
/// </summary>
public static class TimeZoneChoices
{
    public const string Default = "Africa/Cairo";

    public static readonly IReadOnlyList<(string Id, string Label)> All =
    [
        ("Africa/Cairo", "Cairo"),
        ("Asia/Riyadh", "Riyadh"),
        ("Asia/Dubai", "Dubai"),
        ("Asia/Kuwait", "Kuwait"),
        ("Asia/Qatar", "Doha"),
        ("Asia/Amman", "Amman"),
        ("Asia/Beirut", "Beirut"),
        ("Africa/Casablanca", "Casablanca"),
        ("Africa/Tunis", "Tunis"),
        ("Europe/Istanbul", "Istanbul"),
        ("Europe/London", "London"),
        ("Europe/Berlin", "Berlin, Paris, Rome"),
        ("America/New_York", "New York"),
        ("America/Chicago", "Chicago"),
        ("America/Los_Angeles", "Los Angeles"),
        ("UTC", "UTC")
    ];

    public static bool IsKnown(string? id) => All.Any(z => z.Id == id);
}
