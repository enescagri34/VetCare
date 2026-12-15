using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;

namespace VetCare.Services;

public class ApiAccess(SignInManager<ApplicationUser> signIn, ApplicationDbContext db)
{
    public const string Policy = "ApiBearer";
    public const string Owners = RoleNames.Admin + "," + RoleNames.Member;
    public const string Staff = RoleNames.Admin + "," + RoleNames.Veterinarian;

    public async Task<bool> IsActiveAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        if (principal.IsInRole(RoleNames.Admin))
            return true;
        if (!principal.IsInRole(RoleNames.Veterinarian))
            return principal.IsInRole(RoleNames.Member);

        var id = signIn.UserManager.GetUserId(principal);
        return await db.Veterinarians.AnyAsync(v => v.UserId == id && v.IsActive, ct);
    }

    // Kısa ömürlü bilet geçerli olsa bile yetki değişiklikleri hemen uygulansın.
    public async Task<bool> ValidateAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        if (principal.Identity?.IsAuthenticated != true)
            return false;
        var user = await signIn.ValidateSecurityStampAsync(principal);
        if (user == null || !await signIn.CanSignInAsync(user) ||
            await signIn.UserManager.IsLockedOutAsync(user) ||
            await signIn.UserManager.GetTwoFactorEnabledAsync(user))
            return false;

        var roles = await signIn.UserManager.GetRolesAsync(user);
        var issued = principal.FindAll(signIn.Options.ClaimsIdentity.RoleClaimType).Select(c => c.Value);
        return roles.ToHashSet(StringComparer.Ordinal).SetEquals(issued) && await IsActiveAsync(principal, ct);
    }
}
