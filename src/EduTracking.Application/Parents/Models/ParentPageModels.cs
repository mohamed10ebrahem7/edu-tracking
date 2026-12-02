using EduTracking.Domain;

namespace EduTracking.Application.Parents;

/// <summary>A child linked to the signed-in parent by an admin.</summary>
public record ChildSummary(Guid StudentId, string FullName, GradeLevel Grade, string Relationship, string? TimeZoneId)
{
    public string FirstName => FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? FullName;
    public string GradeLabel => Ui.GradeLabel(Grade);
}

/// <summary>The signed-in parent and the children they may see.</summary>
public record ParentHeader(Guid ParentId, string FullName, string? TimeZoneId, IReadOnlyList<ChildSummary> Children)
{
    public string Subtitle => Children.Count switch
    {
        0 => T("Parent"),
        1 => T("Parent of {0}", Children[0].FirstName),
        2 => T("Parent of {0} and {1}", Children[0].FirstName, Children[1].FirstName),
        _ => T("Parent of {0} children", Children.Count)
    };

    /// <summary>The requested child if linked; with no request, the first child. Null otherwise.</summary>
    public ChildSummary? Resolve(Guid? childId) =>
        childId is { } id ? Children.FirstOrDefault(c => c.StudentId == id) : Children.FirstOrDefault();

    public T Apply<T>(T page, ChildSummary? child = null) where T : ParentPageModel
    {
        page.CurrentUserName = FullName;
        page.PanelSubtitle = Subtitle;
        page.Children = Children;
        page.Child = child;
        return page;
    }
}

/// <summary>What every parent page needs: the topbar, and the child switcher on child pages.</summary>
public abstract class ParentPageModel
{
    public string CurrentUserName { get; set; } = "Parent";
    public string? PanelSubtitle { get; set; }
    public IReadOnlyList<ChildSummary> Children { get; set; } = [];

    /// <summary>The child the page is about; null on family-wide pages.</summary>
    public ChildSummary? Child { get; set; }
}

/// <summary>"My Children": what is coming up across the family, then one card per child.</summary>
public class ParentHomeViewModel : ParentPageModel
{
    /// <summary>How far back "recent absences" looks.</summary>
    public const int AbsenceWindowDays = 14;

    public IReadOnlyList<ChildCard> Cards { get; init; } = [];
    public IReadOnlyList<StatCard> Stats { get; init; } = [];
    public IReadOnlyList<FamilyItem<Students.StudentMeeting>> Upcoming { get; init; } = [];
    public IReadOnlyList<FamilyItem<Students.MyRequestRow>> Pending { get; init; } = [];
    public IReadOnlyList<FamilyItem<Students.ExamResultRow>> Results { get; init; } = [];
    public IReadOnlyList<FamilyItem<Students.StudentMeeting>> Absences { get; init; } = [];
}

/// <summary>Something about one of the children, on a family-wide list.</summary>
public record FamilyItem<T>(ChildSummary Child, T Item);

public record ChildCard(
    ChildSummary Child,
    string? School,
    int CurrentClasses,
    int PendingRequests,
    Students.StudentMeeting? NextMeeting);

public class ParentAccountViewModel : ParentPageModel
{
    public string UserName { get; init; } = "";
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public string TimeZone { get; init; } = "";
    public IReadOnlyList<LinkedChild> LinkedChildren { get; init; } = [];

    /// <summary>Children the parent added who are waiting for the school to approve them.</summary>
    public IReadOnlyList<string> ChildrenAwaitingApproval { get; init; } = [];
}

public record LinkedChild(string Name, string GradeLabel, string Relationship, bool IsPrimaryContact);

/// <summary>A child's week, as the parent sees it.</summary>
public class ParentScheduleViewModel : ParentPageModel
{
    public Students.StudentWeekViewModel Week { get; init; } = new();
}

/// <summary>A child's past sessions, without feedback the teacher kept from parents.</summary>
public class ParentHistoryViewModel : ParentPageModel
{
    public Students.StudentHistoryViewModel History { get; init; } = new();
}

/// <summary>A child's classes and join requests.</summary>
public class ParentClassesViewModel : ParentPageModel
{
    public Students.MyClassesViewModel Classes { get; init; } = new();
    public Guid ParentId { get; init; }
}

/// <summary>Classes the child could join, for the child's grade.</summary>
public class ParentCatalogViewModel : ParentPageModel
{
    public Students.ClassCatalogViewModel Catalog { get; init; } = new();
}

public class ParentClassViewModel : ParentPageModel
{
    public Students.ClassDetailViewModel Class { get; init; } = new();
}

/// <summary>A child's results, as the parent may see them.</summary>
public class ParentReportViewModel : ParentPageModel
{
    public Students.StudentReportViewModel Report { get; init; } = new();
}

/// <summary>"Add a child": the parent creates their child's account.</summary>
public class AddChildViewModel : ParentPageModel
{
    public Accounts.ChildAccountForm Form { get; init; } = new();
    public bool SignUpOpen { get; init; }
    public bool RequiresApproval { get; init; }
}

/// <summary>"Link a child": connect to a child who already has an account, using their code.</summary>
public class LinkChildViewModel : ParentPageModel
{
    public bool LinkingOpen { get; init; }
    public string? UserName { get; init; }
    public string? Relationship { get; init; }
    public string? Error { get; init; }
}

/// <summary>Teachers who take private sessions, for a parent to book for their children.</summary>
public class ParentTeachersViewModel : ParentPageModel
{
    public int? SubjectId { get; init; }
    public IReadOnlyList<Booking.SubjectOption> Subjects { get; init; } = [];
    public IReadOnlyList<Booking.BookableTeacher> Teachers { get; init; } = [];
    public string ZoneName { get; init; } = "";
}

/// <summary>One teacher's free slots, seen by a parent.</summary>
public class ParentTeacherSlotsViewModel : ParentPageModel
{
    public Booking.TeacherSlotsView Slots { get; init; } = new();
}

/// <summary>A parent booking a private session for one or more of their children.</summary>
public class ParentBookingViewModel : ParentPageModel
{
    public Booking.BookingFormView Booking { get; init; } = new();
    public int? SubjectId { get; init; }
    public string? Message { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<Guid> SelectedChildIds { get; init; } = [];
}
