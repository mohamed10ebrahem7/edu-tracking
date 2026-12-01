using System.Security.Claims;
using EduTracking.Application.Students;
using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

/// <summary>
/// The student portal. Every query and every post is scoped to the signed-in student's id,
/// so one student can never see or change another's classes, requests or marks.
/// </summary>
[Authorize(Roles = AppRoles.Student)]
public class StudentController(StudentPortalService portal) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = await portal.GetHomeAsync(StudentId);
        return model is null ? MissingProfile() : View(model);
    }

    // ---------- account ----------

    [HttpGet]
    public async Task<IActionResult> Account()
    {
        var model = await portal.GetAccountAsync(StudentId);
        return model is null ? MissingProfile() : View(model);
    }

    // ---------- shared ----------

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
