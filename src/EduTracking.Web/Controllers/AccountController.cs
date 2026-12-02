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
using Microsoft.AspNetCore.RateLimiting;

namespace EduTracking.Web.Controllers;

public class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    AccountSelfService self,
    RegistrationService registration) : Controller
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

        // An account waiting for approval says so, but only once the right password is given,
        // so the form still cannot be used to discover which usernames exist.
        if (user is { IsActive: false, AwaitingApproval: true } && await userManager.CheckPasswordAsync(user, model.Password))
        {
            ModelState.AddModelError(string.Empty, T("Your account is waiting for the school to approve it."));
            return View(model);
        }

        // Deliberately the same message whether the user is missing, deactivated, or the
        // password is wrong, so the form cannot be used to discover valid usernames.
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, T("Invalid username or password."));
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(
            user, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, T("This account is locked. Try again later."));
            return View(model);
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, T("Invalid username or password."));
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

    // ---------- sign-up ----------

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", RolePanel.ControllerFor(User));
        }

        return registration.Options.Enabled ? View() : View("RegistrationClosed");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult RegisterStudent()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", RolePanel.ControllerFor(User));
        }

        return registration.Options.Enabled ? View(new StudentRegistrationForm()) : View("RegistrationClosed");
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RegistrationLimits.Policy)]
    public async Task<IActionResult> RegisterStudent(StudentRegistrationForm form)
    {
        if (!registration.Options.Enabled)
        {
            return View("RegistrationClosed");
        }

        if (!ModelState.IsValid)
        {
            return View(form);
        }

        var result = await registration.RegisterStudentAsync(form);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(form);
        }

        return await SignInNewAccountAsync(result);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult RegisterParent()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", RolePanel.ControllerFor(User));
        }

        return registration.Options.Enabled ? View(new ParentRegistrationForm()) : View("RegistrationClosed");
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RegistrationLimits.Policy)]
    public async Task<IActionResult> RegisterParent(ParentRegistrationForm form)
    {
        if (!registration.Options.Enabled)
        {
            return View("RegistrationClosed");
        }

        if (!ModelState.IsValid)
        {
            return View(form);
        }

        var result = await registration.RegisterParentAsync(form);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(form);
        }

        return await SignInNewAccountAsync(result);
    }

    /// <summary>Signs the new account straight in, unless it must wait for an admin first.</summary>
    private async Task<IActionResult> SignInNewAccountAsync(RegistrationResult result)
    {
        if (result.AwaitingApproval)
        {
            return View("RegistrationPending");
        }

        var user = await userManager.FindByIdAsync(result.UserId.ToString());
        await signInManager.SignInAsync(user!, isPersistent: false);

        var roles = await userManager.GetRolesAsync(user!);
        TempData["Success"] = T("Welcome! Your account is ready.");
        return RedirectToAction("Index", RolePanel.ControllerFor(roles));
    }

    // ---------- passwords ----------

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

        TempData["Success"] = T("Your password has been changed.");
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
