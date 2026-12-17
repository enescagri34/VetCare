using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using VetCare.Controllers;
using VetCare.Data;
using VetCare.DTOs;
using VetCare.Models;
using Xunit;

namespace VetCare.Tests;

public sealed class AppointmentFixture : IAsyncLifetime
{
    // Bağlantı her çalıştırmada üretilir. Uygulamanın yerel ayarlarını kullanma.
    private readonly string connection =
        $@"Server=(localdb)\MSSQLLocalDB;Database=VetCareTests_{Guid.NewGuid():N};Integrated Security=true;TrustServerCertificate=true;MultipleActiveResultSets=true";
    private readonly string password = Guid.NewGuid().ToString("N") + "aA1!";
    private WebApplicationFactory<AppointmentsController> app = null!;
    private bool created;
    public IServiceProvider Services => app.Services;
    public Action<IServiceCollection>? ConfigureTestServices { get; set; }
    private int day;

    public ClaimsPrincipal Member { get; private set; } = null!;
    public ClaimsPrincipal Other { get; private set; } = null!;
    public ClaimsPrincipal Admin { get; private set; } = null!;
    public ClaimsPrincipal Vet { get; private set; } = null!;
    public ClaimsPrincipal OtherVet { get; private set; } = null!;
    public ClaimsPrincipal InactiveVet { get; private set; } = null!;
    public int PetId { get; private set; }
    public int OtherPetId { get; private set; }
    public int VetId { get; private set; }
    public int OtherVetId { get; private set; }
    public int InactiveVetId { get; private set; }
    public int ServiceId { get; private set; }
    public int UnassignedId { get; private set; }

    public ApplicationDbContext Open() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlServer(connection).Options);

    public async Task InitializeAsync()
    {
        await using var db = Open();
        Assert.False(await db.Database.CanConnectAsync());
        // Identity anahtar uzunlukları uygulamada AddDefaultIdentity ile belirlenir.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connection));
        services.AddDefaultIdentity<ApplicationUser>().AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        await using (var provider = services.BuildServiceProvider())
        {
            using var migrationScope = provider.CreateScope();
            var context = migrationScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await context.Database.MigrateAsync();
        }
        created = true;

        app = new WebApplicationFactory<AppointmentsController>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connection));
                // Gerçek REST ve MCP uçlarına aynı izole test sunucusu üzerinden ulaş.
                services.AddHttpClient("ClinicLoopback").ConfigurePrimaryHttpMessageHandler(() => app.Server.CreateHandler());
                ConfigureTestServices?.Invoke(services);
            });
        });

        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        async Task<ClaimsPrincipal> AddUser(string name, string role)
        {
            var email = name + "@example.test";
            var user = new ApplicationUser
            {
                FirstName = name, LastName = "Test", Email = email,
                UserName = email, EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            return new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Name, email),
                new Claim(ClaimTypes.Role, role)
            ], "Test"));
        }

        Member = await AddUser("owner", RoleNames.Member);
        Other = await AddUser("other", RoleNames.Member);
        Admin = await AddUser("admin", RoleNames.Admin);
        Vet = await AddUser("vet", RoleNames.Veterinarian);
        OtherVet = await AddUser("second", RoleNames.Veterinarian);
        InactiveVet = await AddUser("inactive", RoleNames.Veterinarian);

        var clinic = new Clinic { Name = "Test", Address = "Sakarya" };
        foreach (var weekday in Enum.GetValues<DayOfWeek>())
            db.ClinicWorkingHours.Add(new ClinicWorkingHour
            {
                Clinic = clinic, DayOfWeek = weekday,
                OpeningTime = new(9, 0), ClosingTime = new(17, 0)
            });

        var service = new Service { Name = "Kontrol", Clinic = clinic, DurationMinutes = 30, Price = 200 };
        var unassigned = new Service { Name = "Diğer", Clinic = clinic, DurationMinutes = 15 };
        db.Services.Add(unassigned);

        Veterinarian AddVet(ClaimsPrincipal user, bool active = true)
        {
            var vet = new Veterinarian
            {
                UserId = user.FindFirst(ClaimTypes.NameIdentifier)!.Value,
                Clinic = clinic, IsActive = active
            };
            db.VeterinarianServices.Add(new VeterinarianService { Veterinarian = vet, Service = service });
            return vet;
        }

        Pet AddPet(ClaimsPrincipal owner, string name) => db.Pets.Add(new Pet
        {
            OwnerId = owner.FindFirst(ClaimTypes.NameIdentifier)!.Value,
            Name = name, Species = "Kedi", Breed = "Tekir", Weight = 4,
            BirthDate = new DateOnly(2020, 1, 1)
        }).Entity;

        var vet = AddVet(Vet);
        var second = AddVet(OtherVet);
        var inactive = AddVet(InactiveVet, false);
        var pet = AddPet(Member, "Pati");
        var otherPet = AddPet(Other, "Boncuk");
        await db.SaveChangesAsync();
        (PetId, OtherPetId) = (pet.Id, otherPet.Id);
        (VetId, OtherVetId, InactiveVetId) = (vet.Id, second.Id, inactive.Id);
        (ServiceId, UnassignedId) = (service.Id, unassigned.Id);
    }

    // Her test farklı bir tarihte çalışır. Öğlen 12–13 arasında mola var.
    public async Task<DateTime> NewSlotAsync()
    {
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(Interlocked.Increment(ref day)));
        await using var db = Open();
        foreach (var id in new[] { VetId, OtherVetId })
        foreach (var (start, end) in new[] { (9, 12), (13, 17) })
            db.VeterinarianAvailabilities.Add(new VeterinarianAvailability
            {
                VeterinarianId = id, Date = date, StartTime = new(start, 0), EndTime = new(end, 0)
            });
        await db.SaveChangesAsync();
        return date.ToDateTime(new TimeOnly(10, 0));
    }

    public HttpClient EnvironmentClient(string environment, string seedEmail, string seedPassword,
        bool evaluation = false)
    {
        var host = app.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["AdminSeed:Email"] = seedEmail, ["AdminSeed:Password"] = seedPassword,
                    ["Evaluation:Enabled"] = evaluation.ToString(), ["Evaluation:Email"] = seedEmail,
                    ["Evaluation:Password"] = seedPassword
                }));
        });
        return host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
    }

    public async Task<HttpClient> ClientAsync(ClaimsPrincipal? user = null)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        if (user == null)
            return client;

        const string login = "/Identity/Account/Login";
        var result = await client.PostAsync(login, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = user.Identity!.Name!,
            ["Input.Password"] = password,
            ["__RequestVerificationToken"] = await TokenAsync(client, login)
        }));
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        return client;
    }

    public Task<HttpResponseMessage> RequestTokenAsync(HttpClient client, ClaimsPrincipal user) =>
        client.PostAsJsonAsync("/api/auth/token", new { email = user.Identity!.Name, password });

    public Task<HttpResponseMessage> ConnectAssistantAsync(HttpClient client) =>
        PostAsync(client, "/assistant/connect", new() { ["password"] = password });

    public async Task<HttpClient> ApiClientAsync(ClaimsPrincipal user)
    {
        var client = await ClientAsync();
        using var response = await RequestTokenAsync(client, user);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var token = await response.Content.ReadFromJsonAsync<AccessTokenDto>();
        Assert.NotNull(token);
        Assert.Equal("Bearer", token.TokenType);
        Assert.True(token.ExpiresIn > 0 && !string.IsNullOrEmpty(token.AccessToken));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(token.TokenType, token.AccessToken);
        return client;
    }

    public async Task<int> AddAppointmentAsync(AppointmentStatus status = AppointmentStatus.Completed,
        int? vetId = null, int? petId = null, DateTime? start = null)
    {
        await using var db = Open();
        var time = start ?? DateTime.Today.AddDays(-2).AddHours(10);
        var appointment = new Appointment
        {
            PetId = petId ?? PetId, VeterinarianId = vetId ?? VetId, ServiceId = ServiceId,
            Status = status, StartTime = time, EndTime = time.AddMinutes(30), DurationMinutes = 30
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
        return appointment.Id;
    }

    public static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path,
        Dictionary<string, string> fields, string tokenPage = "/Appointments")
    {
        fields["__RequestVerificationToken"] = await TokenAsync(client, tokenPage);
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    public static async Task<string> TokenAsync(HttpClient client, string path = "/Appointments")
    {
        var html = await client.GetStringAsync(path);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success);
        return token.Groups[1].Value;
    }

    public async Task DisposeAsync()
    {
        if (app != null)
            await app.DisposeAsync();

        if (created)
        {
            await using var db = Open();
            Assert.StartsWith("VetCareTests_", db.Database.GetDbConnection().Database);
            await db.Database.EnsureDeletedAsync();
        }
    }
}
