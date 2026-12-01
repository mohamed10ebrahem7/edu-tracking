namespace EduTracking.Application.Students;

/// <summary>
/// What every student page needs for the shared panel shell: the name in the topbar and
/// the grade line under it.
/// </summary>
public abstract class StudentPageModel
{
    public string CurrentUserName { get; set; } = "Student";
    public string? PanelSubtitle { get; set; }
}

/// <summary>The signed-in student as the portal sees them.</summary>
public record StudentProfileHeader(
    Guid StudentId,
    string FullName,
    Domain.GradeLevel GradeLevel,
    string? TimeZoneId)
{
    public string Subtitle => Ui.GradeLabel(GradeLevel);

    public T Apply<T>(T page) where T : StudentPageModel
    {
        page.CurrentUserName = FullName;
        page.PanelSubtitle = Subtitle;
        return page;
    }
}

/// <summary>The placeholder landing page until the dashboard is built.</summary>
public class StudentHomeViewModel : StudentPageModel;
