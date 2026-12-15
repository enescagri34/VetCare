using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VetCare.Data;
using VetCare.Models;
using VetCare.Services;
using Xunit;
using static VetCare.Tests.AppointmentFixture;
using static System.Net.HttpStatusCode;

namespace VetCare.Tests;

public class FinalTests(AppointmentFixture f) : IClassFixture<AppointmentFixture>
{
    private static Dictionary<string, string> Form(Appointment a, DateTime start) => new()
    {
        ["Version"] = AppointmentService.Version(a).ToString(), ["Date"] = start.ToString("yyyy-MM-dd"),
        ["PetId"] = a.PetId.ToString(), ["ServiceId"] = a.ServiceId.ToString(),
        ["VeterinarianId"] = a.VeterinarianId.ToString(), ["StartTime"] = start.ToString("yyyy-MM-ddTHH:mm:ss"),
        ["OwnerNotes"] = "<script>marker</script>", ["Price"] = "1", ["Status"] = "Completed"
    };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EditExcludesSelfAndReplans(bool admin)
    {
        var time = await f.NewSlotAsync();
        var id = await f.AddAppointmentAsync(AppointmentStatus.Approved, start: time);
        using var client = await f.ClientAsync(admin ? f.Admin : f.Member);
        var path = $"/Appointments/Edit/{id}";
        await using var db = f.Open();
        var row = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == id);
        var url = $"/Appointments/Slots?serviceId={f.ServiceId}&veterinarianId={f.VetId}&date={time:yyyy-MM-dd}&editingId={id}";
        Assert.Contains("10:00", await client.GetStringAsync(url));
        var form = Form(row, time.AddMinutes(15));
        Assert.Equal(Redirect, (await PostAsync(client, path, form, path)).StatusCode);
        var changed = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == id);
        Assert.Equal(AppointmentStatus.Pending, changed.Status);
        Assert.Equal(200m, changed.Price);
        Assert.Equal(time.AddMinutes(45), changed.EndTime);
        Assert.Contains("&lt;script&gt;marker", await client.GetStringAsync("/Appointments/Details/" + id));
        Assert.Equal(Conflict, (await PostAsync(client, path, form)).StatusCode);
    }

    [Fact]
    public async Task UpdateCannotCollideOrSwitchPet()
    {
        var time = await f.NewSlotAsync();
        var id = await f.AddAppointmentAsync(AppointmentStatus.Pending, start: time);
        await f.AddAppointmentAsync(AppointmentStatus.Pending, start: time.AddHours(1));
        await using var db = f.Open();
        var row = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == id);
        using var owner = await f.ClientAsync(f.Member);
        var path = $"/Appointments/Edit/{id}";
        var data = Form(row, time.AddMinutes(45));
        Assert.Equal(Conflict, (await PostAsync(owner, path, data)).StatusCode);
        data["PetId"] = f.OtherPetId.ToString();
        Assert.Equal(NotFound, (await PostAsync(owner, path, data)).StatusCode);
        Assert.Equal(time, (await db.Appointments.FindAsync(id))!.StartTime);
    }

    [Fact]
    public async Task ConcurrentEditAndCreateAllowOnlyOneReservation()
    {
        var time = await f.NewSlotAsync();
        var id = await f.AddAppointmentAsync(AppointmentStatus.Pending, start: time);
        await using var first = f.Open();
        await using var second = f.Open();
        var row = await first.Appointments.AsNoTracking().SingleAsync(a => a.Id == id);
        var start = time.AddHours(1);
        var results = await Task.WhenAll(
            new AppointmentService(first).EditAsync(f.Member, id, AppointmentService.Version(row),
                f.PetId, f.VetId, f.ServiceId, start, null),
            new AppointmentService(second).CreateAsync(f.Other, f.OtherPetId, f.VetId, f.ServiceId, start, null));
        Assert.Single(results, r => r.Success);
        Assert.Equal(1, await first.Appointments.CountAsync(a => a.StartTime == start));
    }

    [Fact]
    public async Task EditAndDeleteRequireOwnershipRoleCsrfAndConfirmation()
    {
        var time = await f.NewSlotAsync();
        var id = await f.AddAppointmentAsync(AppointmentStatus.Pending, start: time);
        using var owner = await f.ClientAsync(f.Member);
        using var other = await f.ClientAsync(f.Other);
        using var admin = await f.ClientAsync(f.Admin);
        var path = $"/Appointments/Edit/{id}";
        var delete = $"/Appointments/Delete/{id}";
        await using var db = f.Open();
        var form = Form((await db.Appointments.FindAsync(id))!, time);
        Assert.Equal(NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.Equal(NotFound, (await PostAsync(other, path, form)).StatusCode);
        Assert.Equal(BadRequest, (await owner.PostAsync(path, new FormUrlEncodedContent(Form((await db.Appointments.FindAsync(id))!, time)))).StatusCode);
        Assert.Contains("AccessDenied", (await PostAsync(owner, delete, new() { ["confirm"] = "true" })).Headers.Location!.OriginalString);
        Assert.Equal(BadRequest, (await admin.PostAsync(delete, null)).StatusCode);
        Assert.Equal(BadRequest, (await PostAsync(admin, delete, new())).StatusCode);
        Assert.True(await db.Appointments.AnyAsync(a => a.Id == id));
    }

    [Theory]
    [InlineData(AppointmentStatus.Pending, false, false)]
    [InlineData(AppointmentStatus.Approved, false, false)]
    [InlineData(AppointmentStatus.Completed, true, false)]
    [InlineData(AppointmentStatus.Cancelled, true, false)]
    [InlineData(AppointmentStatus.Cancelled, false, true)]
    [InlineData(AppointmentStatus.Rejected, false, true)]
    public async Task PhysicalDeleteRequiresSafeState(AppointmentStatus status, bool linked, bool removable)
    {
        var id = await f.AddAppointmentAsync(status);
        await using var db = f.Open();
        if (linked)
        {
            db.ExaminationRecords.Add(new ExaminationRecord { AppointmentId = id, Findings = "Sample" });
            await db.SaveChangesAsync();
        }
        using var admin = await f.ClientAsync(f.Admin);
        Assert.Equal(Conflict, (await admin.GetAsync("/Appointments/Edit/" + id)).StatusCode);
        var response = await PostAsync(admin, "/Appointments/Delete/" + id, new() { ["confirm"] = "true" });
        Assert.Equal(Redirect, response.StatusCode);
        Assert.Equal(!removable, await db.Appointments.AnyAsync(a => a.Id == id));
        Assert.Equal(linked, await db.ExaminationRecords.AnyAsync(e => e.AppointmentId == id));
    }

    [Fact]
    public async Task EvaluationProfileRequiresExplicitDevelopmentSwitch()
    {
        const string email = "b000000000@sakarya.edu.tr";
        var password = Guid.NewGuid().ToString("N")[..3];
        using var enabled = f.EnvironmentClient("Development", email, password, true);
        var body = new { email, password };
        Assert.Equal(OK, (await enabled.PostAsJsonAsync("/api/auth/token", body)).StatusCode);
        using var disabled = f.EnvironmentClient("Development", "", "");
        using var production = f.EnvironmentClient("Production", email, password, true);
        foreach (var client in new[] { disabled, production })
            Assert.Equal(Unauthorized, (await client.PostAsJsonAsync("/api/auth/token", body)).StatusCode);
        using var repeated = f.EnvironmentClient("Development", email, Guid.NewGuid().ToString("N"), true);
        Assert.Equal(OK, (await repeated.PostAsJsonAsync("/api/auth/token", body)).StatusCode);

        // Eski bir veritabanında aynı adres ve kısa parola olsa bile işaretsiz hesap istisna alamaz.
        await using var db = f.Open();
        var user = await db.Users.SingleAsync(u => u.Email == email);
        await db.UserClaims.Where(c => c.UserId == user.Id && c.ClaimType == VetCare.Data.DbInitializer.EvaluationClaim)
            .ExecuteDeleteAsync();
        Assert.Equal(Unauthorized, (await disabled.PostAsJsonAsync("/api/auth/token", body)).StatusCode);
        const string login = "/Identity/Account/Login";
        var result = await PostAsync(disabled, login,
            new() { ["Input.Email"] = email, ["Input.Password"] = password }, login);
        Assert.Equal(OK, result.StatusCode);
        Assert.Contains("E-posta veya parola", await result.Content.ReadAsStringAsync());

        // Önceki seed'in yalnızca Admin rolü ve kısa parola özeti olan kaydını yeniden oluştur.
        await db.UserClaims.Where(c => c.UserId == user.Id && c.ClaimType == DbInitializer.DevelopmentOnlyClaim)
            .ExecuteDeleteAsync();
        var originalHash = user.PasswordHash;
        using (var scope = f.Services.CreateScope())
        {
            var wrongPassword = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Evaluation:Enabled"] = "true", ["Evaluation:Email"] = email,
                ["Evaluation:Password"] = password + "x"
            }).Build();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                DbInitializer.SeedAsync(scope.ServiceProvider, wrongPassword, isDevelopment: true));
        }
        Assert.False(await db.UserClaims.AnyAsync(c => c.UserId == user.Id));
        using var migrated = f.EnvironmentClient("Development", email, password, true);
        var signIn = await PostAsync(migrated, login,
            new() { ["Input.Email"] = email, ["Input.Password"] = password }, login);
        Assert.Equal(Redirect, signIn.StatusCode);
        Assert.Equal(OK, (await migrated.GetAsync("/Admin")).StatusCode);
        await db.Entry(user).ReloadAsync();
        Assert.True(user.PasswordHash == originalHash);
        var markers = await db.UserClaims.Where(c => c.UserId == user.Id).Select(c => c.ClaimType).ToListAsync();
        Assert.Equal(2, markers.Count);
        Assert.Contains(DbInitializer.DevelopmentOnlyClaim, markers);
        Assert.Contains(DbInitializer.EvaluationClaim, markers);
        Assert.Equal(Unauthorized, (await disabled.PostAsJsonAsync("/api/auth/token", body)).StatusCode);
        Assert.Equal(Unauthorized, (await production.PostAsJsonAsync("/api/auth/token", body)).StatusCode);
    }

    [Fact]
    public async Task DashboardScopesVisitsAndPets()
    {
        await f.AddAppointmentAsync(AppointmentStatus.Pending, f.OtherVetId, f.OtherPetId, await f.NewSlotAsync());
        using var owner = await f.ClientAsync(f.Member);
        using var vet = await f.ClientAsync(f.Vet);
        using var otherVet = await f.ClientAsync(f.OtherVet);
        var response = await owner.GetAsync("/Dashboard");
        var page = await response.Content.ReadAsStringAsync();
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains("Pati", page);
        Assert.DoesNotContain("Boncuk", page);
        Assert.DoesNotContain("Boncuk", await vet.GetStringAsync("/Dashboard"));
        Assert.Contains("Boncuk", await otherVet.GetStringAsync("/Dashboard"));

        using var admin = await f.ClientAsync(f.Admin);
        Assert.Equal(OK, (await admin.GetAsync("/Admin")).StatusCode);
        Assert.Equal(OK, (await owner.GetAsync("/Appointments/Create")).StatusCode);
        Assert.Equal(OK, (await vet.GetAsync("/Availability")).StatusCode);
        foreach (var (client, path) in new[] { (owner, "/Admin"), (vet, "/Admin"),
                     (owner, "/Availability"), (vet, "/Appointments/Create") })
        {
            var denial = await client.GetAsync(path);
            Assert.Equal(Redirect, denial.StatusCode);
            Assert.Contains("AccessDenied", denial.Headers.Location!.OriginalString);
        }
    }

    [Fact]
    public async Task InactiveVetCannotOpenDashboard()
    {
        using var client = await f.ClientAsync(f.InactiveVet);
        var result = await client.GetAsync("/Dashboard");
        Assert.Equal(Redirect, result.StatusCode);
        Assert.Contains("AccessDenied", result.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task PublicCatalogAndDoctorFilterExposeOnlyActiveAssignments()
    {
        await using var db = f.Open();
        db.Services.Add(new Service { Name = "HiddenTest", IsActive = false, DurationMinutes = 30,
            ClinicId = (await db.Services.FindAsync(f.ServiceId))!.ClinicId });
        await db.SaveChangesAsync();
        using var guest = await f.ClientAsync();
        var page = await guest.GetStringAsync("/");
        Assert.Contains("Kontrol", page);
        Assert.DoesNotContain("HiddenTest", page);
        Assert.Contains("vet Test", page);
        Assert.DoesNotContain("inactive Test", page);
        const string path = "/Appointments/Doctors?serviceId=";
        Assert.Equal(Redirect, (await guest.GetAsync(path + f.ServiceId)).StatusCode);
        using var client = await f.ClientAsync(f.Member);
        var doctors = await client.GetFromJsonAsync<JsonElement[]>(path + f.ServiceId);
        Assert.Contains(doctors!, d => d.GetProperty("id").GetInt32() == f.VetId);
        Assert.DoesNotContain(doctors!, d => d.GetProperty("id").GetInt32() == f.InactiveVetId);
        Assert.Equal("[]", await client.GetStringAsync(path + f.UnassignedId));
    }

    [Fact]
    public async Task LocalizedErrorsAndAccountAreReachable()
    {
        using var client = await f.ClientAsync(f.Member);
        Assert.Contains("Hesabım", await client.GetStringAsync("/Identity/Account/Manage"));
        foreach (var (path, status) in new[] { ("/does-not-exist", NotFound), ("/Home/Error", InternalServerError) })
        {
            var result = await client.GetAsync(path);
            Assert.Equal(status, result.StatusCode);
            Assert.Contains("Hata " + (int)status, await result.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task NoteOnlyEditKeepsApprovalAndSlot()
    {
        var time = await f.NewSlotAsync();
        var id = await f.AddAppointmentAsync(AppointmentStatus.Approved, start: time);
        await using var db = f.Open();
        var row = await db.Appointments.SingleAsync(a => a.Id == id);
        row.Price = (await db.Services.FindAsync(f.ServiceId))!.Price;
        await db.SaveChangesAsync();
        using var owner = await f.ClientAsync(f.Member);
        var response = await PostAsync(owner, "/Appointments/Edit/" + id, Form(row, time));
        Assert.Equal(Redirect, response.StatusCode);
        await db.Entry(row).ReloadAsync();
        Assert.Equal(AppointmentStatus.Approved, row.Status);
        Assert.Equal(time, row.StartTime);
        Assert.Equal("<script>marker</script>", row.OwnerNotes);
    }

    [Fact]
    public async Task StartedReservationCannotBeMovedIntoFuture()
    {
        var time = await f.NewSlotAsync();
        var id = await f.AddAppointmentAsync(AppointmentStatus.Approved, start: DateTime.Today.AddDays(-1));
        await using var db = f.Open();
        var row = (await db.Appointments.FindAsync(id))!;
        using var admin = await f.ClientAsync(f.Admin);
        var response = await PostAsync(admin, "/Appointments/Edit/" + id, Form(row, time));
        Assert.Equal(Conflict, response.StatusCode);
        await db.Entry(row).ReloadAsync();
        Assert.True(row.StartTime < DateTime.Now);
    }
}
