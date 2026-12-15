using Microsoft.AspNetCore.Identity;
using VetCare.Models;

namespace VetCare.Data;

// Geliştirme veritabanı başka bir ortama taşınsa da yeni demo hesapları orada oturum açamaz.
public class AccountConfirmation(IWebHostEnvironment environment, IConfiguration config) : IUserConfirmation<ApplicationUser>
{
    // Önceki sürümlerden kalan işaretsiz öğrenci hesapları değerlendirme istisnası alamaz.
    public static async Task<bool> AllowsPasswordAsync(SignInManager<ApplicationUser> signIn,
        IWebHostEnvironment host, string email, int length)
    {
        if (length >= signIn.Options.Password.RequiredLength) return true;
        if (!host.IsDevelopment()) return false;
        if (!email.Trim().EndsWith("@sakarya.edu.tr", StringComparison.OrdinalIgnoreCase)) return true;

        var user = await signIn.UserManager.FindByEmailAsync(email.Trim());
        // Devamındaki Identity oturum denetimi ayrıca açık profili ve e-postayı doğrular.
        return user != null && (await signIn.UserManager.GetClaimsAsync(user))
            .Any(c => c.Type == DbInitializer.EvaluationClaim);
    }

    public async Task<bool> IsConfirmedAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        if (!await manager.IsEmailConfirmedAsync(user))
            return false;

        var claims = await manager.GetClaimsAsync(user);
        if (claims.Any(c => c.Type == DbInitializer.EvaluationClaim))
            return environment.IsDevelopment() && config.GetValue<bool>("Evaluation:Enabled")
                && string.Equals(user.Email, config["Evaluation:Email"], StringComparison.OrdinalIgnoreCase);

        return environment.IsDevelopment() || !claims.Any(c => c.Type == DbInitializer.DevelopmentOnlyClaim);
    }
}
