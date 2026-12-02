using System.Globalization;
using EduTracking.Domain;
using static EduTracking.Application.Localization.Text;

namespace EduTracking.Application.Common;

/// <summary>
/// Small presentation helpers shared by the panel views. Tone keys map to the
/// <c>tone-*</c> classes in panel.css.
/// </summary>
public static class Ui
{
    public static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
        {
            return "?";
        }

        return parts.Length >= 2
            ? $"{char.ToUpper(parts[0][0])}{char.ToUpper(parts[1][0])}"
            : parts[0][..Math.Min(2, parts[0].Length)].ToUpper();
    }

    public static string RoleTone(string role) => role switch
    {
        "Student" => "purple",
        "Teacher" => "green",
        "Parent" => "orange",
        "Admin" => "blue",
        _ => "gray"
    };

    /// <summary>Grade1..Grade12 are numbered 11..22 in the enum, hence the offset.</summary>
    public static string GradeLabel(GradeLevel grade) => grade switch
    {
        GradeLevel.Kg1 => T("KG {0}", 1),
        GradeLevel.Kg2 => T("KG {0}", 2),
        _ => T("Grade {0}", (int)grade - 10)
    };

    /// <summary>Lecture, Review, Exam in the current language.</summary>
    public static string KindLabel(ClassKind kind) => kind switch
    {
        ClassKind.Lecture => T("Lecture"),
        ClassKind.Review => T("Review"),
        ClassKind.Exam => T("Exam"),
        _ => kind.ToString()
    };

    public static string KindLabel(ClassKind? kind) => kind is { } k ? KindLabel(k) : "";

    /// <summary>The weekday's full name in the current language ("Sunday" / "الأحد").</summary>
    public static string DayName(DayOfWeek day) => CultureInfo.CurrentCulture.DateTimeFormat.GetDayName(day);

    /// <summary>A role name for display; role keys stay English in the database.</summary>
    private static bool IsArabic => CultureInfo.CurrentCulture.TwoLetterISOLanguageName == "ar";

    /// <summary>
    /// An English date pattern ("MMM d, yyyy") in the order the current language writes dates:
    /// Arabic puts the day first and uses no comma ("d MMM yyyy").
    /// </summary>
    public static string Pattern(string english) => IsArabic
        ? english.Replace("MMM dd", "d MMM").Replace("MMM d", "d MMM").Replace(", ", " ")
        : english;

    /// <summary>"Dec 1 - 7, 2026" / "1 - 7 ديسمبر 2026".</summary>
    public static string WeekRange(DateOnly start, DateOnly end)
    {
        var culture = CultureInfo.CurrentCulture;
        if (!IsArabic)
        {
            return start.Month == end.Month
                ? $"{start.ToString("MMM d", culture)} - {end.ToString("d, yyyy", culture)}"
                : $"{start.ToString("MMM d", culture)} - {end.ToString("MMM d, yyyy", culture)}";
        }

        return start.Month == end.Month
            ? $"{start.ToString("d", culture)} - {end.ToString("d MMMM yyyy", culture)}"
            : $"{start.ToString("d MMMM", culture)} - {end.ToString("d MMMM yyyy", culture)}";
    }

    /// <summary>
    /// "16:00 - 17:00", isolated left to right so it never reads "17:00 - 16:00" inside Arabic text.
    /// </summary>
    public static string TimeRange(TimeOnly start, TimeOnly end)
    {
        var range = $"{start.ToString("HH:mm", CultureInfo.InvariantCulture)} - {end.ToString("HH:mm", CultureInfo.InvariantCulture)}";
        return IsRightToLeft ? $"\u2066{range}\u2069" : range;
    }

    /// <summary>"a, b, c" with the language's comma (Arabic uses "،").</summary>
    public static string Join(IEnumerable<string> items) => string.Join(T(",") + " ", items);

    /// <summary>How a parent is linked to a child, as stored ("Mother", "Father", "Guardian").</summary>
    public static string RelationshipLabel(string relationship) => relationship switch
    {
        "Mother" => T("Mother"),
        "Father" => T("Father"),
        "Guardian" => T("Guardian"),
        "Other" => T("Other"),
        _ => relationship
    };

    public static string AttendanceLabel(AttendanceStatus status) => status switch
    {
        AttendanceStatus.Present => T("Present"),
        AttendanceStatus.Absent => T("Absent"),
        AttendanceStatus.Late => T("Late"),
        AttendanceStatus.Excused => T("Excused"),
        _ => T("Not marked")
    };

    public static string MemberLabel(MemberStatus status) => status switch
    {
        MemberStatus.Active => T("In class"),
        MemberStatus.Left => T("Left"),
        _ => T("Removed")
    };

    public static string RoleLabel(string role) => role switch
    {
        "Student" => T("Student"),
        "Teacher" => T("Teacher"),
        "Parent" => T("Parent"),
        "Admin" => T("Admin"),
        _ => role
    };

    /// <summary>Time zone by its city name, for the zones offered at sign-up; others as their id.</summary>
    public static string ZoneLabel(string? zoneId) =>
        Accounts.TimeZoneChoices.All.FirstOrDefault(z => z.Id == zoneId) is { Label: { } label } ? T(label) : zoneId ?? "UTC";

    public static string StatusTone(string status) => status switch
    {
        "Active" => "green",
        "Pending" => "orange",
        "Awaiting approval" => "blue",
        "Suspended" => "red",
        _ => "gray"
    };
}
