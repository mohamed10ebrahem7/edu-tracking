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


/// <summary>The student's own details. Admins maintain them, so the page is read-only.</summary>
public class StudentAccountViewModel : StudentPageModel
{
    public string FullName { get; init; } = "";
    public string UserName { get; init; } = "";
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public Domain.GradeLevel GradeLevel { get; init; }
    public string? School { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string TimeZone { get; init; } = "";
    public DateTime MemberSinceUtc { get; init; }
    public IReadOnlyList<string> Guardians { get; init; } = [];

    /// <summary>The student's current parent link code, if one is still valid.</summary>
    public string? ParentLinkCode { get; init; }
    public DateTime? ParentLinkCodeExpiresLocal { get; init; }
    public bool ParentLinkingOpen { get; init; }
}

/// <summary>"Book a Teacher": teachers who take private sessions.</summary>
public class StudentTeachersViewModel : StudentPageModel
{
    public int? SubjectId { get; init; }
    public IReadOnlyList<Booking.SubjectOption> Subjects { get; init; } = [];
    public IReadOnlyList<Booking.BookableTeacher> Teachers { get; init; } = [];
    public string ZoneName { get; init; } = "";
}

/// <summary>One teacher's free slots, to book a private session.</summary>
public class StudentTeacherSlotsViewModel : StudentPageModel
{
    public Booking.TeacherSlotsView Slots { get; init; } = new();
}

/// <summary>Booking a private session: the slot, the subject, the price.</summary>
public class StudentBookingViewModel : StudentPageModel
{
    public Booking.BookingFormView Booking { get; init; } = new();
    public int? SubjectId { get; init; }
    public string? Message { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<string> InviteUserNames { get; init; } = [];
}
