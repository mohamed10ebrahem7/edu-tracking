using EduTracking.Application.Accounts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EduTracking.Web.Infrastructure;

/// <summary>
/// Keeps a user who still has an admin-issued temporary password on the change-password
/// page. Only that page, sign-out and the error pages stay reachable until they change it.
/// </summary>
public class RequirePasswordChangeFilter : IAuthorizationFilter
{
    private static readonly HashSet<string> AllowedAccountActions =
        new(StringComparer.OrdinalIgnoreCase) { "ChangePassword", "Logout", "AccessDenied", "Login" };

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true || !user.HasClaim(c => c.Type == AccountClaims.MustChangePassword))
        {
            return;
        }

        var values = context.RouteData.Values;
        var controller = values["controller"] as string;
        var action = values["action"] as string;

        var allowed = string.Equals(controller, "Account", StringComparison.OrdinalIgnoreCase) && AllowedAccountActions.Contains(action ?? "")
            || string.Equals(controller, "Home", StringComparison.OrdinalIgnoreCase) && string.Equals(action, "Error", StringComparison.OrdinalIgnoreCase)
            || string.Equals(controller, "Language", StringComparison.OrdinalIgnoreCase);

        if (!allowed)
        {
            context.Result = new RedirectToActionResult("ChangePassword", "Account", null);
        }
    }
}
