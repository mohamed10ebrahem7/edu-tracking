using System.Globalization;

namespace EduTracking.Web.Infrastructure;

/// <summary>
/// A bookable slot travels in links and forms as its start time in UTC ("2026-12-03T06:00:00Z").
/// Parsed explicitly as UTC: the default model binder would convert it to the server's local time.
/// </summary>
public static class SlotKey
{
    public static DateTime? Parse(string? value) =>
        DateTime.TryParseExact(value, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc)
            ? DateTime.SpecifyKind(utc, DateTimeKind.Utc)
            : null;
}
