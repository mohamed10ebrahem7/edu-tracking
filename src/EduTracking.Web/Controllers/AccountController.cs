using System.Security.Claims;
using EduTracking.Application.Accounts;
using EduTracking.Domain.Identity;
using EduTracking.Domain.Common;
using EduTracking.Application.Common;
using EduTracking.Web.Infrastructure;
using EduTracking.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EduTracking.Web.Controllers;

public class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    AccountSelfService self) : Controller
{
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", RolePanel.ControllerFor(User));
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByNameAsync(model.UserName);

        // Deliberately the same message whether the user is missing, deactivated, or the
        // password is wrong, so the form cannot be used to discover valid usernames.
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(
            user, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "This account is locked. Try again later.");
            return View(model);
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(model);
        }

        if (user.MustChangePassword)
        {
            return RedirectToAction(nameof(ChangePassword));
        }

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        var roles = await userManager.GetRolesAsync(user);
        return RedirectToAction("Index", RolePanel.ControllerFor(roles));
    }

    [HttpGet]
    [Authorize]
    public IActionResult ChangePassword() =>
        View(new ChangePasswordViewModel { IsRequired = User.HasClaim(c => c.Type == AccountClaims.MustChangePassword) });

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        model.IsRequired = User.HasClaim(c => c.Type == AccountClaims.MustChangePassword);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
        var result = await self.ChangePasswordAsync(userId, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        // Re-issues the cookie so the "must change password" claim disappears straight away.
        if (await userManager.FindByIdAsync(userId.ToString()) is { } user)
        {
            await signInManager.RefreshSignInAsync(user);
        }

        TempData["Success"] = "Your password has been changed.";
        return RedirectToAction("Index", RolePanel.ControllerFor(User));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
