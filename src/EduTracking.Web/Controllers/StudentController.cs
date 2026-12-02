using System.Security.Claims;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain.Identity;
using EduTracking.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

/// <summary>
/// The student portal. Every query and every post is scoped to the signed-in student's id,
/// so one student can never see or change another's classes, requests or marks.
/// </summary>
[Authorize(Roles = AppRoles.Student)]
public class StudentController(
    StudentPortalService portal,
    StudentClassService classes,
    StudentScheduleService schedule,
    StudentReportService reports,
    StudentDashboardService dashboard,
    EduTracking.Application.Parents.ParentLinkService parentLinks,
    EduTracking.Application.Booking.PrivateBookingService booking) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = await dashboard.GetAsync(StudentId);
        return model is null ? MissingProfile() : View(model);
    }

    // ---------- finding a class ----------

    [HttpGet]
    public async Task<IActionResult> Classes(int? subjectId, string? search)
    {
        var model = await classes.GetCatalogAsync(StudentId, new ClassCatalogFilter { SubjectId = subjectId, Search = search });
        return model is null ? MissingProfile() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Class(int id)
    {
        if (await portal.GetHeaderAsync(StudentId) is null)
        {
            return MissingProfile();
        }

        var model = await classes.GetClassAsync(StudentId, id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestToJoin(int id, string? message)
    {
        Report(await classes.RequestToJoinAsync(StudentId, id, message, StudentId));
        return RedirectToAction(nameof(Class), new { id });
    }

    // ---------- private sessions ----------

    [HttpGet]
    public async Task<IActionResult> Teachers(int? subjectId)
    {
        if (await portal.GetHeaderAsync(StudentId) is not { } header)
        {
            return MissingProfile();
        }

        var clock = new EduTracking.Domain.Common.WallClock(header.TimeZoneId);
        return View(header.Apply(new StudentTeachersViewModel
        {
            SubjectId = subjectId,
            Subjects = await booking.SubjectsAsync(),
            Teachers = await booking.ListTeachersAsync(clock, subjectId),
            ZoneName = clock.ZoneName
        }));
    }

    [HttpGet]
    public async Task<IActionResult> Teacher(Guid id, DateOnly? week)
    {
        if (await portal.GetHeaderAsync(StudentId) is not { } header)
        {
            return MissingProfile();
        }

        var slots = await booking.GetSlotsAsync(id, new EduTracking.Domain.Common.WallClock(header.TimeZoneId), week);
        return slots is null ? NotFound() : View(header.Apply(new StudentTeacherSlotsViewModel { Slots = slots }));
    }

    [HttpGet]
    public async Task<IActionResult> Book(Guid teacher, string? start)
    {
        if (await portal.GetHeaderAsync(StudentId) is not { } header)
        {
            return MissingProfile();
        }

        return await BookingPageAsync(header, teacher, start, null, null, null, []);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(Guid teacher, string? start, int subjectId, string? message, List<string>? inviteUserNames)
    {
        if (await portal.GetHeaderAsync(StudentId) is not { } header)
        {
            return MissingProfile();
        }

        if (SlotKey.Parse(start) is not { } startUtc)
        {
            return NotFound();
        }

        var invites = inviteUserNames?.Where(n => !string.IsNullOrWhiteSpace(n)).ToList() ?? [];
        var result = await booking.BookAsync(new EduTracking.Application.Booking.BookingCommand(
            teacher, startUtc, subjectId, [StudentId], StudentId, message) { InviteUserNames = invites });

        if (!result.Succeeded)
        {
            return await BookingPageAsync(header, teacher, start, subjectId, message, result.Error, invites);
        }

        TempData["Success"] = result.Notice;
        return RedirectToAction(nameof(MyClasses));
    }

    private async Task<IActionResult> BookingPageAsync(StudentProfileHeader header, Guid teacher, string? start,
        int? subjectId, string? message, string? error, IReadOnlyList<string> invites)
    {
        var clock = new EduTracking.Domain.Common.WallClock(header.TimeZoneId);
        var form = SlotKey.Parse(start) is { } startUtc ? await booking.GetBookingFormAsync(teacher, startUtc, clock) : null;
        if (form is null)
        {
            TempData["Error"] = error ?? T("That time is no longer free. Pick another one.");
            return RedirectToAction(nameof(Teacher), new { id = teacher });
        }

        return View("Book", header.Apply(new StudentBookingViewModel
        {
            Booking = form, SubjectId = subjectId, Message = message, Error = error, InviteUserNames = invites
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptInvitation(long id)
    {
        Report(await booking.AcceptInvitationAsync(StudentId, id));
        return RedirectToAction(nameof(MyClasses));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeclineInvitation(long id)
    {
        Report(await booking.DeclineInvitationAsync(StudentId, id));
        return RedirectToAction(nameof(MyClasses));
    }

    // ---------- my classes and requests ----------

    [HttpGet]
    public async Task<IActionResult> MyClasses()
    {
        var model = await classes.GetMyClassesAsync(StudentId);
        return model is null ? MissingProfile() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> WithdrawRequest(long id)
    {
        Report(await classes.WithdrawRequestAsync(StudentId, id, StudentId));
        return RedirectToAction(nameof(MyClasses));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LeaveClass(int id)
    {
        Report(await classes.LeaveClassAsync(StudentId, id, StudentId));
        return RedirectToAction(nameof(MyClasses));
    }

    // ---------- schedule ----------

    [HttpGet]
    public async Task<IActionResult> Schedule(DateOnly? week)
    {
        var model = await schedule.GetWeekAsync(StudentId, week);
        return model is null ? MissingProfile() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> History(int page = 1)
    {
        var model = await schedule.GetHistoryAsync(StudentId, page);
        return model is null ? MissingProfile() : View(model);
    }

    // ---------- reports and marks ----------

    [HttpGet]
    public async Task<IActionResult> Reports()
    {
        var model = await reports.GetAsync(StudentId);
        return model is null ? MissingProfile() : View(model);
    }

    // ---------- account ----------

    [HttpGet]
    public async Task<IActionResult> Account()
    {
        var model = await portal.GetAccountAsync(StudentId);
        return model is null ? MissingProfile() : View(model);
    }

    /// <summary>Creates a one-time code the student gives a parent so the parent can link to them.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateParentCode()
    {
        if (!parentLinks.Enabled)
        {
            TempData["Error"] = T("The school links parents. Ask an administrator.");
        }
        else if (await parentLinks.CreateCodeAsync(StudentId) is null)
        {
            return MissingProfile();
        }

        return RedirectToAction(nameof(Account));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelParentCode()
    {
        await parentLinks.CancelCodeAsync(StudentId);
        TempData["Success"] = T("The code no longer works.");
        return RedirectToAction(nameof(Account));
    }

    // ---------- shared ----------

    private void Report(GroupResult result)
    {
        if (result.Succeeded)
        {
            TempData["Success"] = result.Notice;
        }
        else
        {
            TempData["Error"] = result.Error;
        }
    }

    /// <summary>
    /// A student login without a profile (or a deactivated one) has nothing to show; send
    /// them to the access-denied page rather than rendering empty screens.
    /// </summary>
    private IActionResult MissingProfile() => RedirectToAction("AccessDenied", "Account");

    /// <summary>A student's profile shares its key with the account, so this is both.</summary>
    private Guid StudentId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id
        : Guid.Empty;
}
