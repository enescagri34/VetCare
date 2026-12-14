using Microsoft.AspNetCore.Identity;
using VetCare.Models;

namespace VetCare.Data;

// Geliştirme veritabanı başka bir ortama taşınsa da yeni demo hesapları orada oturum açamaz.
public class AccountConfirmation : IUserConfirmation<ApplicationUser>
{
    public async Task<bool> IsConfirmedAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        if (!await manager.IsEmailConfirmedAsync(user))
            return false;

        var claims = await manager.GetClaimsAsync(user);
        return !claims.Any(c => c.Type == DbInitializer.DevelopmentOnlyClaim);
    }
}
