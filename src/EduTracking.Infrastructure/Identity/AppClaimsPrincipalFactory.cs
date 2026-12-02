using System.Security.Claims;
using EduTracking.Application.Accounts;
using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace EduTracking.Infrastructure.Identity;

/// <summary>
/// Adds <see cref="AccountClaims.FullName"/> and <see cref="AccountClaims.MustChangePassword"/> to the cookie, so the web layer can
/// enforce the first-login password change without a database read on every request. The
/// cookie is rebuilt on sign-in, on refresh, and when the security stamp is revalidated.
/// </summary>
public class AppClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        if (!string.IsNullOrWhiteSpace(user.FullName))
        {
            identity.AddClaim(new Claim(AccountClaims.FullName, user.FullName));
        }

        if (user.MustChangePassword)
        {
            identity.AddClaim(new Claim(AccountClaims.MustChangePassword, "true"));
        }

        return identity;
    }
}
