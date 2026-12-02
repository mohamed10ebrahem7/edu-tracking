using EduTracking.Domain;

namespace EduTracking.Application.Admin;

public class ClassFilter : ListFilter
{
    public const string Running = "Running";
    public const string Finished = "Finished";
    public const string Full = "Full";
    public const string Closed = "Closed";
    public static readonly string[] Statuses = [Running, Finished, Full, Closed];

    public Guid? TeacherId { get; init; }
    public int? SubjectId { get; init; }
    public GradeLevel? GradeLevel { get; init; }

    protected override void AddExtraRouteValues(Dictionary<string, string> values)
    {
        if (TeacherId is { } teacher) values["teacherId"] = teacher.ToString();
        if (SubjectId is { } subject) values["subjectId"] = subject.ToString();
        if (GradeLevel is { } grade) values["gradeLevel"] = grade.ToString();
    }
}

/// <summary>Management &gt; Classes: every class, whoever teaches it.</summary>
public class AdminClassesViewModel
{
    public string CurrentUserName { get; init; } = "Admin";
    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public IReadOnlyList<AdminClassRow> Classes { get; init; } = [];
    public IReadOnlyList<SubjectOption> Subjects { get; init; } = [];
    public IReadOnlyList<PersonOption> Teachers { get; init; } = [];
    public ClassFilter Filter { get; init; } = new();
    public PageInfo Page { get; init; } = new();
}

public record PersonOption(Guid Id, string Name);

public record AdminClassRow(
    int Id,
    string Name,
    string Subject,
    Guid TeacherId,
    string Teacher,
    GradeLevel GradeLevel,
    ClassKind Kind,
    int Members,
    int MaxStudents,
    bool IsOpenForEnrollment,
    DateOnly StartDate,
    DateOnly EndDate,
    int Pending,
    int MeetingsHeld,
    int MeetingsLeft)
{
    public string Detail => $"{Ui.GradeLabel(GradeLevel)} - {Ui.KindLabel(Kind)}";
    public bool IsFull => Members >= MaxStudents;
}

/// <summary>One class, read-only, as the admin sees it.</summary>
public class AdminClassDetailViewModel
{
    public string CurrentUserName { get; init; } = "Admin";
    public string ZoneName { get; init; } = "";

    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Subject { get; init; } = "";
    public Guid TeacherId { get; init; }
    public string Teacher { get; init; } = "";
    public GradeLevel GradeLevel { get; init; }
    public ClassKind Kind { get; init; }
    public int Members { get; init; }
    public int MaxStudents { get; init; }
    public bool IsOpenForEnrollment { get; init; }
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public IReadOnlyList<string> Schedule { get; init; } = [];
    public IReadOnlyList<AdminMemberRow> Roster { get; init; } = [];
    public IReadOnlyList<AdminRequestRow> PendingRequests { get; init; } = [];
    public IReadOnlyList<AdminMeetingRow> Meetings { get; init; } = [];

    public string Detail => $"{Ui.GradeLabel(GradeLevel)} - {Ui.KindLabel(Kind)}";
}

public record AdminMemberRow(Guid StudentId, string Name, MemberStatus Status, DateTime JoinedAtUtc);

public record AdminRequestRow(string Student, DateTime RequestedAtUtc, string? Message, string? SentBy);

/// <summary>One meeting with how much of it has been written up.</summary>
public record AdminMeetingRow(long SessionId, int GroupId, string ClassName, string Teacher, DateOnly Date, TimeOnly Start, TimeOnly End,
    SessionStatus Status, bool HasEnded, int Marked, int Expected, bool HasReport)
{
    public string TimeLabel => $"{Start:HH\\:mm} - {End:HH\\:mm}";
    public bool IsCancelled => Status is SessionStatus.Cancelled or SessionStatus.CancelledByTeacher;
    public bool NeedsAttention => HasEnded && !IsCancelled && Expected > 0 && (Status != SessionStatus.Completed || !HasReport);

    public (string Tone, string Label) Badge =>
        IsCancelled ? ("red", T("Cancelled"))
        : NeedsAttention ? ("orange", Status == SessionStatus.Completed ? T("No report") : T("No attendance"))
        : Status == SessionStatus.Completed ? ("blue", T("Completed"))
        : HasEnded ? ("gray", T("No students"))
        : ("purple", T("Upcoming"));
}
