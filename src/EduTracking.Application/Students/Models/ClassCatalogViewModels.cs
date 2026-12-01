using EduTracking.Domain;

namespace EduTracking.Application.Students;

/// <summary>Where the signed-in student stands with one class.</summary>
public enum JoinState
{
    CanRequest,
    Pending,
    Member,
    Full,
    Closed
}

public class ClassCatalogFilter
{
    public int? SubjectId { get; init; }
    public string? Search { get; init; }
}

/// <summary>"Find a Class": every class the student could join, for their grade.</summary>
public class ClassCatalogViewModel : StudentPageModel
{
    public ClassCatalogFilter Filter { get; init; } = new();
    public GradeLevel GradeLevel { get; init; }
    public string ZoneName { get; init; } = "";
    public IReadOnlyList<CatalogSubject> Subjects { get; init; } = [];
    public IReadOnlyList<CatalogClassRow> Classes { get; init; } = [];
}

public record CatalogSubject(int Id, string Name);

public record CatalogClassRow(
    int Id,
    string Name,
    string Subject,
    string Teacher,
    ClassKind Kind,
    IReadOnlyList<string> WeeklyPattern,
    DateTime? NextMeetingLocal,
    int UpcomingMeetings,
    int Members,
    int MaxStudents,
    DateOnly EndDate,
    JoinState State)
{
    public int PlacesLeft => Math.Max(0, MaxStudents - Members);
}

/// <summary>One class seen from the student's side, with the request form.</summary>
public class ClassDetailViewModel : StudentPageModel
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Subject { get; init; } = "";
    public string Teacher { get; init; } = "";
    public string? TeacherBio { get; init; }
    public GradeLevel GradeLevel { get; init; }
    public ClassKind Kind { get; init; }
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public int Members { get; init; }
    public int MaxStudents { get; init; }
    public bool AutoApprove { get; init; }
    public string ZoneName { get; init; } = "";
    public IReadOnlyList<string> WeeklyPattern { get; init; } = [];
    public IReadOnlyList<MeetingRow> UpcomingMeetings { get; init; } = [];

    public JoinState State { get; init; }

    /// <summary>Why the student cannot ask to join; null when they can.</summary>
    public string? BlockedReason { get; init; }

    public int PlacesLeft => Math.Max(0, MaxStudents - Members);
}

public record MeetingRow(DateOnly Date, TimeOnly Start, TimeOnly End)
{
    public string TimeLabel => $"{Start:HH\\:mm} - {End:HH\\:mm}";
}
