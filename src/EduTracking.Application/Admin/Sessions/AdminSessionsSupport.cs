namespace EduTracking.Application.Admin;

/// <summary>Management &gt; Sessions. Read-only; teachers run their own meetings.</summary>
public sealed class AdminSessionsSupport
{
    internal static DateOnly Monday(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
