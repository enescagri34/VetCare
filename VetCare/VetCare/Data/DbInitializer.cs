
using Microsoft.AspNetCore.Identity;
using VetCare.Models;

namespace VetCare.Data
{
    public static class DbInitializer
    {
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

            var adminEmail = configuration["AdminSeed:Email"];
            var adminPassword = configuration["AdminSeed:Password"];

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

            // Ödevde zorunlu tutulan demo parola istisnası
            if (adminPassword == "sau")
            {
                admin.PasswordHash =
                    userManager.PasswordHasher.HashPassword(
                        admin, adminPassword);

                EnsureSuccess(await userManager.CreateAsync(admin));
            }
            else
            {
                EnsureSuccess(await userManager.CreateAsync(
                    admin, adminPassword));
            }

            // Admin rolünü ata
            EnsureSuccess(await userManager.AddToRoleAsync(
                admin, RoleNames.Admin));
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
