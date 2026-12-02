using EduTracking.Domain;

namespace EduTracking.Application.Booking;

/// <summary>A teacher who takes private bookings, as students and parents see them.</summary>
public record BookableTeacher(
    Guid TeacherId,
    string Name,
    string? Bio,
    IReadOnlyList<string> Subjects,
    decimal HourlyRate,
    int MinNoticeHours,
    bool AutoApprove,
    DateTime? NextFreeLocal);

/// <summary>One free slot a private session can be booked into, in the viewer's time zone.</summary>
public record FreeSlot(DateTime StartUtc, DateTime EndUtc, DateOnly Date, TimeOnly Start, TimeOnly End, decimal PricePerStudent)
{
    public string TimeLabel => $"{Start:HH\\:mm} - {End:HH\\:mm}";
    public int Minutes => (int)(EndUtc - StartUtc).TotalMinutes;

    /// <summary>The value posted back when booking: the slot's start in UTC.</summary>
    public string Key => StartUtc.ToString("yyyy-MM-ddTHH:mm:ssZ");
}

public record FreeDay(DateOnly Date, IReadOnlyList<FreeSlot> Slots);

/// <summary>A teacher's free slots for one week, for booking a private session.</summary>
public class TeacherSlotsView
{
    public BookableTeacher Teacher { get; init; } = null!;
    public IReadOnlyList<SubjectOption> SubjectChoices { get; init; } = [];
    public string ZoneName { get; init; } = "";
    public DateOnly WeekStart { get; init; }
    public DateOnly ThisWeekStart { get; init; }
    public IReadOnlyList<FreeDay> Days { get; init; } = [];

    public int SlotCount => Days.Sum(d => d.Slots.Count);
}

public record SubjectOption(int Id, string Name);
