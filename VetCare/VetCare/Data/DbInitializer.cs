
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using VetCare.Models;

namespace VetCare.Data
{
    public static class DbInitializer
    {
        public const string DevelopmentOnlyClaim = "VetCare.DevelopmentOnly";
        public const string EvaluationClaim = "VetCare.Evaluation";

        public static async Task SeedAsync(
            IServiceProvider services,
            IConfiguration configuration,
            bool isDevelopment)
        {
            var roleManager =
                services.GetRequiredService<RoleManager<IdentityRole>>();

            var userManager =
                services.GetRequiredService<UserManager<ApplicationUser>>();

            string[] roles =
            {
                RoleNames.Admin,
                RoleNames.Veterinarian,
                RoleNames.Member
            };

            // Rolleri oluştur
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    EnsureSuccess(
                        await roleManager.CreateAsync(
                            new IdentityRole(role)));
                }
            }

            // Demo admin hesabı sadece geliştirme ortamında oluşturulur.
            if (!isDevelopment)
                return;

            var evaluation = configuration.GetValue<bool>("Evaluation:Enabled");
            var section = evaluation ? "Evaluation" : "AdminSeed";
            var adminEmail = configuration[$"{section}:Email"];
            var adminPassword = configuration[$"{section}:Password"];
            if (evaluation && (string.IsNullOrWhiteSpace(adminPassword) ||
                !System.Text.RegularExpressions.Regex.IsMatch(adminEmail ?? "",
                    @"^[a-zA-Z]\d+@sakarya\.edu\.tr\z", System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
                throw new InvalidOperationException("Değerlendirme e-postasını ve parolasını yerel sırlarda yapılandırın.");

            if (string.IsNullOrWhiteSpace(adminEmail) ||
                string.IsNullOrWhiteSpace(adminPassword))
                return;

            var admin = await userManager.FindByEmailAsync(adminEmail);

            if (admin != null)
            {
                if (!await userManager.IsInRoleAsync(admin, RoleNames.Admin))
                {
                    throw new InvalidOperationException(
                        "Admin e-posta adresi başka bir hesaba ait.");
                }

                if (evaluation)
                    await ConfigureLegacyAdminAsync(userManager, admin, adminEmail, adminPassword);

                return;
            }

            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FirstName = "System",
                LastName = "Administrator",
                EmailConfirmed = true
            };

            var db = services.GetRequiredService<ApplicationDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync();
            if (evaluation)
            {
                // İstisna yalnızca ilk yerel değerlendirme hesabının oluşturulmasına özgüdür.
                admin.PasswordHash = userManager.PasswordHasher.HashPassword(admin, adminPassword);
                EnsureSuccess(await userManager.CreateAsync(admin));
                EnsureSuccess(await userManager.AddClaimAsync(admin, new Claim(EvaluationClaim, "true")));
            }
            else
                EnsureSuccess(await userManager.CreateAsync(admin, adminPassword));
            EnsureSuccess(await userManager.AddClaimAsync(admin,
                new Claim(DevelopmentOnlyClaim, "true")));

            // Admin rolünü ata
            EnsureSuccess(await userManager.AddToRoleAsync(
                admin, RoleNames.Admin));
            await transaction.CommitAsync();
        }

        // Eski seed kısa parolayı hash'lemiş, ancak yerel değerlendirme işaretlerini eklememişti.
        // Bu yol yalnızca açık Development profili ve mevcut Admin rolü doğrulandıktan sonra çağrılır.
        private static async Task ConfigureLegacyAdminAsync(UserManager<ApplicationUser> users,
            ApplicationUser admin, string email, string password)
        {
            var claims = await users.GetClaimsAsync(admin);
            if (claims.Any(c => c.Type == EvaluationClaim))
                return;

            // Normal bir yönetici hesabını dönüştürme veya parolasını değiştirme.
            if (!admin.EmailConfirmed || !string.Equals(admin.UserName, email, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(admin.Email, email, StringComparison.OrdinalIgnoreCase) ||
                (await users.GetRolesAsync(admin)).Count != 1 ||
                password.Length >= users.Options.Password.RequiredLength ||
                admin.PasswordHash == null ||
                users.PasswordHasher.VerifyHashedPassword(admin, admin.PasswordHash, password)
                    == PasswordVerificationResult.Failed)
                throw new InvalidOperationException("Mevcut yönetici yerel değerlendirme hesabı olarak doğrulanamadı.");

            var missing = new List<Claim> { new(EvaluationClaim, "true") };
            if (!claims.Any(c => c.Type == DevelopmentOnlyClaim))
                missing.Add(new Claim(DevelopmentOnlyClaim, "true"));

            EnsureSuccess(await users.AddClaimsAsync(admin, missing));
        }

        private static void EnsureSuccess(IdentityResult result)
        {
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    string.Join("; ",
                        result.Errors.Select(e => e.Description)));
            }
        }
    }
}
