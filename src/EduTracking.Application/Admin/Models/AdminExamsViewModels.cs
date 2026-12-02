using EduTracking.Domain;

namespace EduTracking.Application.Admin;

public class ExamFilter : ListFilter
{
    public const string Upcoming = "Upcoming";
    public const string Draft = "Draft";
    public const string AwaitingRelease = "AwaitingRelease";
    public const string Released = "Released";
    public static readonly (string Value, string Label)[] Statuses =
        [(Upcoming, N("Upcoming")), (Draft, N("Draft")), (AwaitingRelease, N("Marks not released")), (Released, N("Results released"))];

    public Guid? TeacherId { get; init; }
    public int? SubjectId { get; init; }

    protected override void AddExtraRouteValues(Dictionary<string, string> values)
    {
        if (TeacherId is { } teacher) values["teacherId"] = teacher.ToString();
        if (SubjectId is { } subject) values["subjectId"] = subject.ToString();
    }
}

/// <summary>Management &gt; Exams: every exam, whoever set it.</summary>
public class AdminExamsViewModel
{
    public string CurrentUserName { get; init; } = "Admin";
    public string ZoneName { get; init; } = "";
    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public IReadOnlyList<AdminExamRow> Exams { get; init; } = [];
    public IReadOnlyList<SubjectOption> Subjects { get; init; } = [];
    public IReadOnlyList<PersonOption> Teachers { get; init; } = [];
    public ExamFilter Filter { get; init; } = new();
    public PageInfo Page { get; init; } = new();
}

public record AdminExamRow(
    int Id,
    string Title,
    string Subject,
    GradeLevel GradeLevel,
    Guid TeacherId,
    string Teacher,
    DateTime? WhenLocal,
    bool IsPublished,
    bool Released,
    int Expected,
    ExamStatistics Statistics)
{
    public (string Tone, string Label) Badge =>
        !IsPublished ? ("gray", T("Draft"))
        : Released ? ("blue", T("Results out"))
        : Statistics.Marked > 0 ? ("orange", T("Marks not released"))
        : ("green", T("Published"));
}

/// <summary>Figures over the marked attempts of one exam.</summary>
public record ExamStatistics(int Marked, decimal? AveragePercent, decimal? PassRate, decimal? Highest, decimal? Lowest)
{
    public static ExamStatistics From(IReadOnlyCollection<decimal> scores, decimal total, decimal pass) =>
        scores.Count == 0 || total <= 0
            ? new(0, null, null, null, null)
            : new(scores.Count,
                Math.Round(scores.Average() / total * 100, 1),
                Math.Round(scores.Count(s => s >= pass) * 100m / scores.Count, 0),
                scores.Max(),
                scores.Min());
}

public class AdminExamDetailViewModel
{
    public string CurrentUserName { get; init; } = "Admin";
    public AdminExamRow Exam { get; init; } = null!;
    public decimal TotalMarks { get; init; }
    public decimal PassMarks { get; init; }
    public int? DurationMinutes { get; init; }
    public DateTime? ReleasedLocal { get; init; }
    public IReadOnlyList<AdminExamResultRow> Results { get; init; } = [];
}

public record AdminExamResultRow(Guid StudentId, string Student, decimal? Score, string? Grade, string? Feedback, decimal Total, decimal Pass)
{
    public decimal? Percent => Score is { } s && Total > 0 ? Math.Round(s / Total * 100, 1) : null;
    public bool? Passed => Score is { } s ? s >= Pass : null;
}
