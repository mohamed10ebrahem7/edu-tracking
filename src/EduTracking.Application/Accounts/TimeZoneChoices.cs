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
        ("Africa/Cairo", N("Cairo")),
        ("Asia/Riyadh", N("Riyadh")),
        ("Asia/Dubai", N("Dubai")),
        ("Asia/Kuwait", N("Kuwait")),
        ("Asia/Qatar", N("Doha")),
        ("Asia/Amman", N("Amman")),
        ("Asia/Beirut", N("Beirut")),
        ("Africa/Casablanca", N("Casablanca")),
        ("Africa/Tunis", N("Tunis")),
        ("Europe/Istanbul", N("Istanbul")),
        ("Europe/London", N("London")),
        ("Europe/Berlin", N("Berlin, Paris, Rome")),
        ("America/New_York", N("New York")),
        ("America/Chicago", N("Chicago")),
        ("America/Los_Angeles", N("Los Angeles")),
        ("UTC", N("UTC"))
    ];

    public static bool IsKnown(string? id) => All.Any(z => z.Id == id);
}
