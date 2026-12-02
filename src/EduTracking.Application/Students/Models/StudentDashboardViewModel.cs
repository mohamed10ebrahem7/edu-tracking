namespace EduTracking.Application.Students;

/// <summary>The student's landing page: what is next, what is waiting, how it is going.</summary>
public class StudentDashboardViewModel : StudentPageModel
{
    public string FirstName { get; init; } = "";
    public string ZoneName { get; init; } = "";
    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public IReadOnlyList<StudentMeeting> Upcoming { get; init; } = [];
    public IReadOnlyList<MyRequestRow> PendingRequests { get; init; } = [];
    public IReadOnlyList<ExamResultRow> RecentResults { get; init; } = [];
    public IReadOnlyList<UpcomingExamRow> UpcomingExams { get; init; } = [];
    public int CurrentClasses { get; init; }

    /// <summary>Private sessions another student invited this student into.</summary>
    public int Invitations { get; init; }

    public StudentMeeting? Next => Upcoming.Count > 0 ? Upcoming[0] : null;
}
