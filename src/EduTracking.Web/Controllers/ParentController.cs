using System.Security.Claims;
using EduTracking.Application.Parents;
using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

/// <summary>
/// The parent portal. Every page is scoped to the signed-in parent, and a child page only
/// opens for a child an admin linked to them; any other child id is a 404.
/// </summary>
[Authorize(Roles = AppRoles.Parent)]
public class ParentController(ParentPortalService portal) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = await portal.GetHomeAsync(ParentId);
        return model is null ? MissingProfile() : View(model);
    }

    // ---------- one child's schedule ----------

    [HttpGet]
    public Task<IActionResult> Schedule(Guid? child, DateOnly? week) =>
        ForChildAsync(child, async (header, c) => View(await portal.GetScheduleAsync(header, c, week)));

    [HttpGet]
    public Task<IActionResult> History(Guid? child, int page = 1) =>
        ForChildAsync(child, async (header, c) => View(await portal.GetHistoryAsync(header, c, page)));

    // ---------- account ----------

    [HttpGet]
    public async Task<IActionResult> Account()
    {
        var model = await portal.GetAccountAsync(ParentId);
        return model is null ? MissingProfile() : View(model);
    }

    // ---------- shared ----------

    /// <summary>
    /// Runs a child page for a child linked to this parent: the requested one, or the first
    /// when none is named. An unlinked child is a 404; a parent with no children sees a note.
    /// </summary>
    private async Task<IActionResult> ForChildAsync(Guid? childId, Func<ParentHeader, ChildSummary, Task<IActionResult>> page)
    {
        if (await portal.GetHeaderAsync(ParentId) is not { } header)
        {
            return MissingProfile();
        }

        if (header.Resolve(childId) is { } child)
        {
            return await page(header, child);
        }

        return childId is null ? View("NoChildren", header.Apply(new ParentHomeViewModel())) : NotFound();
    }

    private IActionResult MissingProfile() => RedirectToAction("AccessDenied", "Account");

    /// <summary>A parent's profile shares its key with the account, so this is both.</summary>
    private Guid ParentId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id
        : Guid.Empty;
}
