using System.ComponentModel.DataAnnotations;
using EduTracking.Domain;

namespace EduTracking.Application.Teaching;

/// <summary>Create or edit an exam. Times are entered in the teacher's own time zone.</summary>
public class ExamFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(200)]
    public string Title { get; set; } = "";

    [Display(Name = "Subject")]
    [Range(1, int.MaxValue, ErrorMessage = "Pick a subject.")]
    public int SubjectId { get; set; }

    [Display(Name = "Grade")]
    public GradeLevel GradeLevel { get; set; } = GradeLevel.Grade7;

    [Display(Name = "Total marks")]
    [Range(1, 1000)]
    public decimal TotalMarks { get; set; } = 100;

    [Display(Name = "Pass mark")]
    [Range(0, 1000)]
    public decimal PassMarks { get; set; } = 50;

    [Display(Name = "Date")]
    [DataType(DataType.Date)]
    [Required(ErrorMessage = "Pick the date of the exam.")]
    public DateOnly? Date { get; set; }

    [Display(Name = "Start time")]
    [DataType(DataType.Time)]
    [Required(ErrorMessage = "Pick the start time.")]
    public TimeOnly? StartTime { get; set; }

    [Display(Name = "Duration (minutes)")]
    [Range(5, 600)]
    public int? DurationMinutes { get; set; } = 60;

    [Display(Name = "Publish (students can see it)")]
    public bool IsPublished { get; set; } = true;

    // ---------- filled in for display ----------

    public string CurrentUserName { get; set; } = "Teacher";
    public string? Subjects { get; set; }
    public string ZoneName { get; set; } = "";
    public IReadOnlyList<SubjectChoice> AvailableSubjects { get; set; } = [];

    /// <summary>Marks already entered freeze the marking scheme and keep the exam published.</summary>
    public bool HasMarks { get; set; }

    public bool IsNew => Id == 0;
}

/// <summary>"Exams": every exam the teacher has set.</summary>
public class TeacherExamsViewModel
{
    public string CurrentUserName { get; init; } = "Teacher";
    public string? Subjects { get; init; }
    public string ZoneName { get; init; } = "";
    public IReadOnlyList<TeacherExamRow> Upcoming { get; init; } = [];
    public IReadOnlyList<TeacherExamRow> Past { get; init; } = [];
}

public record TeacherExamRow(
    int Id,
    string Title,
    string Subject,
    GradeLevel GradeLevel,
    DateTime? WhenLocal,
    int? DurationMinutes,
    decimal TotalMarks,
    bool IsPublished,
    int Students,
    int Marked,
    bool ResultsReleased)
{
    public string GradeLabel => Ui.GradeLabel(GradeLevel);
}

/// <summary>The marking sheet of one exam.</summary>
public class GradebookViewModel
{
    public string CurrentUserName { get; init; } = "Teacher";
    public string? Subjects { get; init; }

    public int ExamId { get; init; }
    public string Title { get; init; } = "";
    public string Subject { get; init; } = "";
    public GradeLevel GradeLevel { get; init; }
    public DateTime? WhenLocal { get; init; }
    public decimal TotalMarks { get; init; }
    public decimal PassMarks { get; init; }
    public bool IsPublished { get; init; }
    public bool HasStarted { get; init; }
    public DateTime? ResultsReleasedLocal { get; init; }

    public IReadOnlyList<GradebookRow> Rows { get; init; } = [];

    /// <summary>The teacher's other current students, who can be added if they sat the exam.</summary>
    public IReadOnlyList<StudentChoice> OtherStudents { get; init; } = [];

    public bool ResultsReleased => ResultsReleasedLocal is not null;
    public int MarkedCount => Rows.Count(r => r.Score is not null);
    public bool CanMark => IsPublished && HasStarted;
    public bool CanRelease => CanMark && !ResultsReleased && MarkedCount > 0;
    public decimal? AveragePercent => MarkedCount == 0 || TotalMarks <= 0
        ? null
        : Math.Round(Rows.Where(r => r.Score is not null).Average(r => r.Score!.Value) / TotalMarks * 100, 1);
}

public record GradebookRow(Guid StudentId, string Name, GradeLevel Grade, bool IsExpected, decimal? Score, string? LetterGrade, string? Feedback);

public record StudentChoice(Guid Id, string Name);

/// <summary>One student's line of the marking sheet. An empty score means not marked.</summary>
public class MarkInput
{
    public Guid StudentId { get; set; }
    public decimal? Score { get; set; }
    public string? LetterGrade { get; set; }
    public string? Feedback { get; set; }
}
