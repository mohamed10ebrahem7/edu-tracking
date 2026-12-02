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

    // ---------- account ----------

    [HttpGet]
    public async Task<IActionResult> Account()
    {
        var model = await portal.GetAccountAsync(ParentId);
        return model is null ? MissingProfile() : View(model);
    }

    // ---------- shared ----------

    private IActionResult MissingProfile() => RedirectToAction("AccessDenied", "Account");

    /// <summary>A parent's profile shares its key with the account, so this is both.</summary>
    private Guid ParentId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id
        : Guid.Empty;
}
