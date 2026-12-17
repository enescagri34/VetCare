
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using VetCare.Data;
using VetCare.Models;
using VetCare.Services;
using VetCare.Controllers.Api;
using VetCare.Mcp;
using VetCare.Assistant;

var builder = WebApplication.CreateBuilder(args);

// Geliştirme çerezleri ve belirteçleri diğer ortamlarda doğrulanmamalı.
var evaluation = builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Evaluation:Enabled");
if (evaluation)
    builder.Services.AddDataProtection().SetApplicationName("VetCare.Development.Evaluation");
else if (!builder.Environment.IsDevelopment())
{
    builder.Services.AddDataProtection().SetApplicationName($"VetCare.{builder.Environment.EnvironmentName}");
}
builder.Services.AddScoped<IUserConfirmation<ApplicationUser>, AccountConfirmation>();

// Veritabanı bağlantısı
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' not found.");

// Entity Framework Core
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Identity ve rol yapılandırması
builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = true;

    options.User.RequireUniqueEmail = true;

    // Parola güvenliği
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;

    // Hesap kilitleme
    options.Lockout.DefaultLockoutTimeSpan =
        TimeSpan.FromMinutes(5);

    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
})
.AddRoles<IdentityRole>()
.AddErrorDescriber<TurkishIdentityErrors>()
.AddEntityFrameworkStores<ApplicationDbContext>();

// MVC ve Razor Pages servisleri
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();
builder.Services.AddVetCareApi();
var localMcp = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
if (localMcp)
{
    builder.AddVetCareMcp();
    builder.Services.AddVetCareAssistant();
}

builder.Services.AddScoped<AppointmentService>();
builder.Services.AddScoped<ExaminationService>();
builder.Services.AddScoped<PetHistoryService>();
builder.Services.AddScoped<DashboardService>();
var app = builder.Build();

// HTTP Request Pipeline
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
    app.MapOpenApi();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseLocalMcp(localMcp);
app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/assistant"), branch =>
    branch.Use(async (ctx, next) =>
    {
        ctx.Response.Headers.CacheControl = "no-store";
        if (!AssistantAccess.IsLocal(ctx, app.Environment))
        {
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        await next();
    }));
app.UseVetCareApi();
app.UseHttpsRedirection();
app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/api") && !ctx.Request.Path.StartsWithSegments("/mcp")
    && ctx.Request.Method == "GET", pages => pages.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}"));

app.UseRouting();

// Kimlik doğrulama ve yetkilendirme
app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/api") && !ctx.Request.Path.StartsWithSegments("/mcp"),
    mvc => mvc.UseAuthentication());
app.UseAuthorization();
if (localMcp)
    app.MapMcp("/mcp").RequireAuthorization(ApiAccess.Policy);
app.MapControllers();

// Statik dosyalar
app.MapStaticAssets();

// MVC Routing
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// Identity sayfaları
app.MapRazorPages()
    .WithStaticAssets();

// Roller ve yönetici hesabının oluşturulması
using (var scope = app.Services.CreateScope())
{
    await DbInitializer.SeedAsync(
        scope.ServiceProvider,
        app.Configuration,
        app.Environment.IsDevelopment());
}

app.Run();
