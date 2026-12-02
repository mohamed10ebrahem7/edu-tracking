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

/// <summary>The confirmation step before booking one free slot.</summary>
public class BookingFormView
{
    /// <summary>How many friends a student may invite into one private session.</summary>
    public const int MaxInvites = 5;

    public BookableTeacher Teacher { get; init; } = null!;
    public FreeSlot Slot { get; init; } = null!;
    public IReadOnlyList<SubjectOption> Subjects { get; init; } = [];
    public string ZoneName { get; init; } = "";
}

/// <summary>What to book: a slot, a subject, and the students it is for.</summary>
public record BookingCommand(
    Guid TeacherId,
    DateTime StartUtc,
    int SubjectId,
    IReadOnlyList<Guid> StudentIds,
    Guid ActingUserId,
    string? Message)
{
    /// <summary>
    /// Other students the booking student invites by username. Each must accept before their place
    /// goes to the teacher, so nobody is put into a session without agreeing to it.
    /// </summary>
    public IReadOnlyList<string> InviteUserNames { get; init; } = [];
}

public record BookingResult(bool Succeeded, string? Error, int GroupId = 0, string? Notice = null, decimal Total = 0)
{
    public static BookingResult Fail(string error) => new(false, error);
}
