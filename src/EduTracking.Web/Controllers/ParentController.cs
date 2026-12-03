using System.Security.Claims;
using EduTracking.Application.Accounts;
using EduTracking.Application.Booking;
using EduTracking.Application.Parents;
using EduTracking.Application.Students;
using EduTracking.Application.Teaching;
using EduTracking.Domain.Common;
using EduTracking.Domain.Identity;
using EduTracking.Web.Infrastructure;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace EduTracking.Web.Controllers;

/// <summary>
/// The parent portal. Every page is scoped to the signed-in parent, and a child page only
/// opens for a child an admin linked to them; any other child id is a 404.
/// </summary>
[Authorize(Roles = AppRoles.Parent)]
public class ParentController(ISender sender, IOptions<RegistrationOptions> registration) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = await sender.Send(new GetParentHomeQuery(ParentId));
        return model is null ? MissingProfile() : View(model);
    }

    // ---------- one child's schedule ----------

    [HttpGet]
    public Task<IActionResult> Schedule(Guid? child, DateOnly? week) =>
        ForChildAsync(child, async (header, c) => View(await sender.Send(new GetChildScheduleQuery(header, c, week))));

    [HttpGet]
    public Task<IActionResult> History(Guid? child, int page = 1) =>
        ForChildAsync(child, async (header, c) => View(await sender.Send(new GetChildHistoryQuery(header, c, page))));

    // ---------- one child's results ----------

    [HttpGet]
    public Task<IActionResult> Reports(Guid? child) =>
        ForChildAsync(child, async (header, c) => View(await sender.Send(new GetChildReportQuery(header, c))));

    // ---------- one child's classes ----------

    [HttpGet]
    public Task<IActionResult> Classes(Guid? child) =>
        ForChildAsync(child, async (header, c) => View(await sender.Send(new GetChildClassesQuery(header, c))));

    [HttpGet]
    public Task<IActionResult> FindClass(Guid? child, int? subjectId, string? search) =>
        ForChildAsync(child, async (header, c) =>
            View(await sender.Send(new GetChildCatalogQuery(header, c, new ClassCatalogFilter { SubjectId = subjectId, Search = search }))));

    [HttpGet]
    public Task<IActionResult> Class(Guid? child, int id) =>
        ForChildAsync(child, async (header, c) =>
            await sender.Send(new GetChildClassQuery(header, c, id)) is { } model ? View(model) : NotFound());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> RequestToJoin(Guid child, int id, string? message) =>
        ForChildAsync(child, async (header, c) =>
        {
            Report(await sender.Send(new RequestJoinForChildCommand(header, c, id, message)));
            return RedirectToAction(nameof(Class), new { child, id });
        });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> WithdrawRequest(Guid child, long id) =>
        ForChildAsync(child, async (header, c) =>
        {
            Report(await sender.Send(new WithdrawChildRequestCommand(header, c, id)));
            return RedirectToAction(nameof(Classes), new { child });
        });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> LeaveClass(Guid child, int id) =>
        ForChildAsync(child, async (header, c) =>
        {
            Report(await sender.Send(new LeaveClassForChildCommand(header, c, id)));
            return RedirectToAction(nameof(Classes), new { child });
        });

    // ---------- private sessions for the children ----------

    [HttpGet]
    public async Task<IActionResult> Teachers(Guid? child, int? subjectId)
    {
        if (await sender.Send(new GetParentHeaderQuery(ParentId)) is not { } header)
        {
            return MissingProfile();
        }

        var clock = new WallClock(header.TimeZoneId);
        return View(header.Apply(new ParentTeachersViewModel
        {
            SubjectId = subjectId,
            Subjects = await sender.Send(new GetBookableSubjectsQuery()),
            Teachers = await sender.Send(new GetBookableTeachersQuery(clock, subjectId)),
            ZoneName = clock.ZoneName
        }, header.Resolve(child)));
    }

    [HttpGet]
    public async Task<IActionResult> Teacher(Guid id, Guid? child, DateOnly? week)
    {
        if (await sender.Send(new GetParentHeaderQuery(ParentId)) is not { } header)
        {
            return MissingProfile();
        }

        var slots = await sender.Send(new GetTeacherSlotsQuery(id, new WallClock(header.TimeZoneId), week));
        return slots is null
            ? NotFound()
            : View(header.Apply(new ParentTeacherSlotsViewModel { Slots = slots }, header.Resolve(child)));
    }

    [HttpGet]
    public async Task<IActionResult> Book(Guid teacher, string? start, Guid? child)
    {
        if (await sender.Send(new GetParentHeaderQuery(ParentId)) is not { } header)
        {
            return MissingProfile();
        }

        if (header.Children.Count == 0)
        {
            return View("NoChildren", header.Apply(new ParentHomeViewModel()));
        }

        var selected = header.Resolve(child) is { } c ? new List<Guid> { c.StudentId } : [];
        return await BookingPageAsync(header, teacher, start, null, null, null, selected);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(Guid teacher, string? start, int subjectId, string? message, List<Guid>? children)
    {
        if (await sender.Send(new GetParentHeaderQuery(ParentId)) is not { } header)
        {
            return MissingProfile();
        }

        if (SlotKey.Parse(start) is not { } startUtc)
        {
            return NotFound();
        }

        var chosen = children ?? [];
        var result = await sender.Send(new BookForChildrenCommand(ParentId, teacher, startUtc, subjectId, chosen, message));
        if (!result.Succeeded)
        {
            return await BookingPageAsync(header, teacher, start, subjectId, message, result.Error, chosen);
        }

        TempData["Success"] = result.Notice;
        return RedirectToAction(nameof(Classes), new { child = chosen[0] });
    }

    private async Task<IActionResult> BookingPageAsync(ParentHeader header, Guid teacher, string? start,
        int? subjectId, string? message, string? error, IReadOnlyList<Guid> selected)
    {
        var clock = new WallClock(header.TimeZoneId);
        var form = SlotKey.Parse(start) is { } startUtc ? await sender.Send(new GetBookingFormQuery(teacher, startUtc, clock)) : null;
        var child = selected.Count > 0 ? header.Resolve(selected[0]) : null;
        if (form is null)
        {
            TempData["Error"] = error ?? T("That time is no longer free. Pick another one.");
            return RedirectToAction(nameof(Teacher), new { id = teacher, child = child?.StudentId });
        }

        return View("Book", header.Apply(new ParentBookingViewModel
        {
            Booking = form, SubjectId = subjectId, Message = message, Error = error, SelectedChildIds = selected
        }, child));
    }

    // ---------- adding a child ----------

    [HttpGet]
    public async Task<IActionResult> AddChild()
    {
        if (await sender.Send(new GetParentHeaderQuery(ParentId)) is not { } header)
        {
            return MissingProfile();
        }

        return View(header.Apply(new AddChildViewModel
        {
            Form = new ChildAccountForm { TimeZoneId = TimeZoneFor(header) },
            SignUpOpen = registration.Value.Enabled,
            RequiresApproval = registration.Value.RequireApproval
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RegistrationLimits.Policy)]
    public async Task<IActionResult> AddChild([Bind(Prefix = "Form")] ChildAccountForm form)
    {
        if (await sender.Send(new GetParentHeaderQuery(ParentId)) is not { } header)
        {
            return MissingProfile();
        }

        var model = header.Apply(new AddChildViewModel
        {
            Form = form,
            SignUpOpen = registration.Value.Enabled,
            RequiresApproval = registration.Value.RequireApproval
        });

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await sender.Send(new AddChildAccountCommand(ParentId, form));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        TempData["Success"] = result.AwaitingApproval
            ? T("{0}'s account is created. It appears here once the school approves it.", form.FullName)
            : T("{0}'s account is ready. They sign in as {1}.", form.FullName, form.UserName);
        return result.AwaitingApproval ? RedirectToAction(nameof(Account)) : RedirectToAction(nameof(Index));
    }

    // ---------- linking an existing child ----------

    [HttpGet]
    public async Task<IActionResult> LinkChild()
    {
        if (await sender.Send(new GetParentHeaderQuery(ParentId)) is not { } header)
        {
            return MissingProfile();
        }

        return View(header.Apply(new LinkChildViewModel { LinkingOpen = registration.Value.Enabled }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RegistrationLimits.Policy)]
    public async Task<IActionResult> LinkChild(string? userName, string? code, string? relationship)
    {
        if (await sender.Send(new GetParentHeaderQuery(ParentId)) is not { } header)
        {
            return MissingProfile();
        }

        var result = await sender.Send(new LinkChildCommand(ParentId, userName, code, relationship));
        if (result.Succeeded)
        {
            TempData["Success"] = result.Notice;
            return RedirectToAction(nameof(Index));
        }

        return View(header.Apply(new LinkChildViewModel
        {
            LinkingOpen = registration.Value.Enabled,
            UserName = userName,
            Relationship = relationship,
            Error = result.Error
        }));
    }

    private static string TimeZoneFor(ParentHeader header) =>
        TimeZoneChoices.IsKnown(header.TimeZoneId) ? header.TimeZoneId! : TimeZoneChoices.Default;

    // ---------- account ----------

    [HttpGet]
    public async Task<IActionResult> Account()
    {
        var model = await sender.Send(new GetParentAccountQuery(ParentId));
        return model is null ? MissingProfile() : View(model);
    }

    // ---------- shared ----------

    /// <summary>
    /// Runs a child page for a child linked to this parent: the requested one, or the first
    /// when none is named. An unlinked child is a 404; a parent with no children sees a note.
    /// </summary>
    private async Task<IActionResult> ForChildAsync(Guid? childId, Func<ParentHeader, ChildSummary, Task<IActionResult>> page)
    {
        if (await sender.Send(new GetParentHeaderQuery(ParentId)) is not { } header)
        {
            return MissingProfile();
        }

        if (header.Resolve(childId) is { } child)
        {
            return await page(header, child);
        }

        return childId is null ? View("NoChildren", header.Apply(new ParentHomeViewModel())) : NotFound();
    }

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

    private IActionResult MissingProfile() => RedirectToAction("AccessDenied", "Account");

    /// <summary>A parent's profile shares its key with the account, so this is both.</summary>
    private Guid ParentId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id
        : Guid.Empty;
}
