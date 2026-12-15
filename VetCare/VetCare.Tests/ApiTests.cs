using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VetCare.Models;
using Xunit;
using Xunit.Abstractions;
using static System.Net.HttpStatusCode;

namespace VetCare.Tests;

public class ApiTests(AppointmentFixture fixture, ITestOutputHelper log) : IClassFixture<AppointmentFixture>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response, HttpStatusCode expected = OK)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadAsStringAsync();
        foreach (var field in new[] { "passwordHash", "securityStamp", "concurrencyStamp", "accessToken",
            "refreshToken", "userId", "ownerId", "connectionString", "stackTrace", "SqlException" })
            Assert.False(body.Contains(field, StringComparison.OrdinalIgnoreCase), field);

        if ((int)expected >= 400)
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = JsonSerializer.Deserialize<JsonElement>(body);
        if ((int)expected >= 400)
            Assert.Equal((int)expected, json.GetProperty("status").GetInt32());
        return json;
    }

    private static async Task<JsonElement> Get(HttpClient client, string path, HttpStatusCode status = OK) =>
        await Json(await client.GetAsync(path), status);

    private static int Total(JsonElement result) => result.GetProperty("totalCount").GetInt32();
    private static int Id(JsonElement result) => result.GetProperty("id").GetInt32();
    private static JsonElement[] Items(JsonElement result) => result.GetProperty("items").EnumerateArray().ToArray();

    private string Slots(DateTime time) =>
        $"/api/appointments/available-slots?serviceId={fixture.ServiceId}&veterinarianId={fixture.VetId}&date={time:yyyy-MM-dd}";

    private object Request(DateTime start, int? vet = null, int? pet = null) => new
    {
        petId = pet ?? fixture.PetId, veterinarianId = vet ?? fixture.VetId, serviceId = fixture.ServiceId,
        startTime = start.ToString("yyyy-MM-ddTHH:mm:ss"), ownerNotes = "Test"
    };

    private async Task<JsonElement> Create(HttpClient client, DateTime start)
    {
        var response = await client.PostAsJsonAsync("/api/appointments", Request(start));
        var data = await Json(response, Created);
        Assert.Equal($"/api/appointments/{Id(data)}", response.Headers.Location?.AbsolutePath);
        return data;
    }

    [Theory]
    [InlineData("/api/pets")]
    [InlineData("/api/appointments")]
    [InlineData("/api/appointments/available-slots")]
    public async Task UnauthorizedGetsJsonWithoutLoginRedirect(string path)
    {
        using var client = await fixture.ClientAsync();
        await Get(client, path, Unauthorized);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid");
        await Get(client, path, Unauthorized);
    }

    [Fact]
    public async Task CookieAloneNeverAuthorizesApi()
    {
        using var cookie = await fixture.ClientAsync(fixture.Admin);
        Assert.Equal(OK, (await cookie.GetAsync("/Admin")).StatusCode);
        await Get(cookie, "/api/appointments", Unauthorized);
        await Json(await cookie.PostAsJsonAsync("/api/appointments", Request(await fixture.NewSlotAsync())), Unauthorized);
    }

    [Fact]
    public async Task IdentityBearerAccessDoesNotCreateMvcSession()
    {
        using var client = await fixture.ApiClientAsync(fixture.Member);
        Assert.Equal(fixture.PetId, Id(Assert.Single(Items(await Get(client, "/api/pets")))));
        Assert.Equal(Redirect, (await client.GetAsync("/Appointments")).StatusCode);
        await Get(client, "/api/pets/" + fixture.OtherPetId, NotFound);
    }

    [Fact]
    public async Task PublicCatalogFiltersServicesAndPaginates()
    {
        using var client = await fixture.ClientAsync();
        var query = "/api/services?search=Kontrol&minDuration=30&maxDuration=30&minPrice=200&maxPrice=200&isActive=true";
        var page = await Get(client, query);
        Assert.Equal(1, Total(page));
        Assert.Equal(fixture.ServiceId, Id(Assert.Single(Items(page))));
        Assert.Equal(20, page.GetProperty("pageSize").GetInt32());
        var first = await Get(client, "/api/services?pageSize=1");
        var second = await Get(client, "/api/services?pageSize=1&page=2");
        Assert.Equal(2, first.GetProperty("totalPages").GetInt32());
        Assert.NotEqual(Id(Items(first)[0]), Id(Items(second)[0]));
        Assert.Empty(Items(await Get(client, "/api/services?page=3&pageSize=1")));
        Assert.Equal(0, Total(await Get(client, "/api/services?maxPrice=100&search=Kontrol")));
        var clinic = Assert.Single((await Get(client, "/api/clinics")).EnumerateArray());
        await Get(client, $"/api/clinics/{Id(clinic)}");
        Assert.Equal(7, (await Get(client, $"/api/clinics/{Id(clinic)}/working-hours")).GetArrayLength());
        Assert.Equal(fixture.ServiceId, Id(await Get(client, $"/api/services/{fixture.ServiceId}")));
    }

    [Fact]
    public async Task OnlyDevelopmentPublishesBearerOpenApi()
    {
        using var client = await fixture.ClientAsync();
        Assert.Equal(NotFound, (await client.GetAsync("/openapi/v1.json")).StatusCode);
        using var development = fixture.EnvironmentClient("Development", "", "");
        var json = await development.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var paths = json.GetProperty("paths");
        Assert.Equal(23, paths.EnumerateObject().Count());
        foreach (var path in paths.EnumerateObject())
        {
            if (path.Value.TryGetProperty("get", out var read))
                Assert.True(read.GetProperty("responses").GetProperty("200").TryGetProperty("content", out _), path.Name);
        }
        Assert.True(paths.GetProperty("/api/appointments").GetProperty("post")
            .GetProperty("responses").GetProperty("201").TryGetProperty("content", out _));
        Assert.True(paths.GetProperty("/api/appointments").GetProperty("post").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/api/services").GetProperty("get").TryGetProperty("security", out _));
        Assert.False(paths.TryGetProperty("/register", out _));
    }

    [Fact]
    public async Task CreateStatusLifecycleAndExamples()
    {
        var time = await fixture.NewSlotAsync();
        using var owner = await fixture.ApiClientAsync(fixture.Member);
        using var vet = await fixture.ApiClientAsync(fixture.Vet);
        var slots = await Get(owner, Slots(time));
        var slot = Assert.Single(slots.EnumerateArray(), s => s.GetProperty("startTime").GetDateTime() == time);
        Assert.Equal(time.AddMinutes(30), slot.GetProperty("endTime").GetDateTime());
        var saved = await Create(owner, time);
        var path = $"/api/appointments/{Id(saved)}";
        Assert.Equal("Pending", saved.GetProperty("status").GetString());
        Assert.Equal(Id(saved), Id(await Get(owner, path)));
        var error = await Json(await owner.PostAsJsonAsync("/api/appointments", Request(time)), Conflict);
        Assert.Equal("SlotUnavailable", error.GetProperty("code").GetString());
        log.WriteLine($"Slot {Slots(time)} {slot}");
        log.WriteLine($"Request {JsonSerializer.Serialize(Request(time))}");
        log.WriteLine($"Created {path} {saved}");
        log.WriteLine($"Conflict {error}");
        Assert.Equal(NoContent, (await vet.PostAsync(path + "/approve", null)).StatusCode);
        Assert.Equal("Approved", (await Get(owner, path)).GetProperty("status").GetString());
        await Json(await owner.PostAsJsonAsync(path + "/cancel", new { expectedStatus = "Pending" }), Conflict);
        Assert.Equal(NoContent, (await owner.PostAsJsonAsync(path + "/cancel", new { expectedStatus = "Approved" })).StatusCode);
        Assert.Equal("Cancelled", (await Get(owner, path)).GetProperty("status").GetString());
        Assert.NotEqual(Id(saved), Id(await Create(owner, time)));
    }

    [Theory]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("page=2147483647")]
    [InlineData("pageSize=abc")]
    [InlineData("minPrice=90&maxPrice=80")]
    [InlineData("minDuration=31&maxDuration=20")]
    public async Task InvalidPublicFiltersReturnValidationDetails(string query)
    {
        using var client = await fixture.ClientAsync();
        var error = await Get(client, "/api/services?" + query, BadRequest);
        Assert.True(error.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task InactiveCatalogEntriesAreNeverPublished()
    {
        await using var db = fixture.Open();
        var clinic = await db.Clinics.SingleAsync(c => c.Name == "Test");
        var service = new Service { Name = "Hidden", Clinic = clinic, IsActive = false, DurationMinutes = 15 };
        db.Services.Add(service);
        db.VeterinarianServices.Add(new VeterinarianService { Service = service, VeterinarianId = fixture.VetId });
        await db.SaveChangesAsync();
        using var client = await fixture.ClientAsync();
        Assert.Empty(Items(await Get(client, "/api/services?search=Hidden")));
        Assert.Empty(Items(await Get(client, "/api/services?isActive=false")));
        await Get(client, $"/api/services/{service.Id}", NotFound);
        Assert.Empty(Items(await Get(client, $"/api/veterinarians?serviceId={service.Id}")));
        Assert.DoesNotContain("Hidden", (await Get(client, $"/api/veterinarians/{fixture.VetId}")).GetRawText());
        Assert.DoesNotContain(Items(await Get(client, "/api/veterinarians")), v => Id(v) == fixture.InactiveVetId);
        foreach (var suffix in new[] { "", "/services", "/specializations", "/availability" })
            await Get(client, $"/api/veterinarians/{fixture.InactiveVetId}{suffix}", NotFound);
    }

    [Fact]
    public async Task CombinedVetFiltersAndSubresourcesUseRealFreeTime()
    {
        var time = await fixture.NewSlotAsync();
        var date = DateOnly.FromDateTime(time);
        await using var db = fixture.Open();
        var specialty = new Specialization { Name = "Test Alanı" };
        db.VeterinarianSpecializations.Add(new VeterinarianSpecialization
            { VeterinarianId = fixture.VetId, Specialization = specialty });
        await db.SaveChangesAsync();

        using var client = await fixture.ClientAsync();
        const string list = "/api/veterinarians";
        var path = $"{list}/{fixture.VetId}";
        var byService = $"serviceId={fixture.ServiceId}";
        var bySpecialty = $"specializationId={specialty.Id}";
        var combined = $"{list}?{byService}&{bySpecialty}&date={time:yyyy-MM-dd}&search=vet";
        Assert.Equal(2, Total(await Get(client, $"{list}?{byService}")));
        Assert.Equal(0, Total(await Get(client, $"{list}?serviceId={fixture.UnassignedId}")));
        Assert.Equal(fixture.VetId, Id(Assert.Single(Items(await Get(client, $"{list}?{bySpecialty}")))));
        Assert.Equal(1, Total(await Get(client, combined)));
        Assert.Equal(0, Total(await Get(client, $"{list}?{bySpecialty}&search=second")));
        Assert.Equal(fixture.ServiceId, Id(Assert.Single((await Get(client, path + "/services")).EnumerateArray())));
        Assert.Equal(specialty.Id, Id(Assert.Single((await Get(client, path + "/specializations")).EnumerateArray())));
        Assert.Equal(2, Total(await Get(client, $"{path}/availability?date={date:yyyy-MM-dd}")));

        // Aralık kaydı kaldığı halde 30 dakikalık hizmete yer kalmıyor.
        await db.VeterinarianAvailabilities.Where(a => a.Date == date && a.VeterinarianId == fixture.VetId)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.EndTime, a => a.StartTime.AddMinutes(15)));
        Assert.Equal(0, Total(await Get(client, combined)));
        Assert.Equal(fixture.OtherVetId,
            Id(Assert.Single(Items(await Get(client, $"{list}?date={date:yyyy-MM-dd}")))));
        using var owner = await fixture.ApiClientAsync(fixture.Member);
        Assert.Empty((await Get(owner, Slots(time))).EnumerateArray());
    }

    [Fact]
    public async Task FullReservationExcludesVetFromFilteredPageAndMvcSlots()
    {
        var time = await fixture.NewSlotAsync();
        var date = DateOnly.FromDateTime(time);
        await using var db = fixture.Open();
        await db.VeterinarianAvailabilities.Where(a => a.Date == date && a.VeterinarianId == fixture.VetId)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.IsAvailable, false));
        db.VeterinarianAvailabilities.Add(new VeterinarianAvailability
        {
            VeterinarianId = fixture.VetId, Date = date, StartTime = new(10, 0), EndTime = new(10, 30)
        });
        await db.SaveChangesAsync();
        using var owner = await fixture.ApiClientAsync(fixture.Member);
        using var mvc = await fixture.ClientAsync(fixture.Member);
        var url = Slots(time).Replace("/api/appointments/available-slots", "/Appointments/Slots");
        var list = $"/api/veterinarians?serviceId={fixture.ServiceId}&date={date:yyyy-MM-dd}&pageSize=1";
        Assert.Equal(2, Total(await Get(owner, list)));
        Assert.Contains("10:00", await mvc.GetStringAsync(url));
        var saved = await Create(owner, time);
        Assert.DoesNotContain("10:00", await mvc.GetStringAsync(url));
        Assert.Empty((await Get(owner, Slots(time))).EnumerateArray());
        var page = await Get(owner, list);
        Assert.Equal(1, Total(page));
        Assert.Equal(fixture.OtherVetId, Id(Assert.Single(Items(page))));
        Assert.Equal(NoContent, (await owner.PostAsync($"/api/appointments/{Id(saved)}/cancel", null)).StatusCode);
        Assert.Equal(2, Total(await Get(owner, list)));
        Assert.Contains("10:00", await mvc.GetStringAsync(url));
    }

    [Theory]
    [InlineData("Z")]
    [InlineData("+03:00")]
    [InlineData("-03:00")]
    [InlineData("invalid")]
    [InlineData("past")]
    [InlineData("future")]
    public async Task InvalidBookingTimeIsRejected(string suffix)
    {
        using var client = await fixture.ApiClientAsync(fixture.Member);
        var time = await fixture.NewSlotAsync();
        var value = suffix switch
        {
            "past" => DateTime.Today.AddDays(-1).ToString("yyyy-MM-ddTHH:mm:ss"),
            "future" => DateTime.Today.AddDays(91).ToString("yyyy-MM-ddTHH:mm:ss"),
            _ => time.ToString("yyyy-MM-ddTHH:mm:ss") + suffix
        };
        var error = await Json(await client.PostAsJsonAsync("/api/appointments", new
        {
            petId = fixture.PetId, serviceId = fixture.ServiceId, veterinarianId = fixture.VetId,
            startTime = value
        }), BadRequest);
        Assert.True(error.TryGetProperty("errors", out _));
    }

    [Theory]
    [InlineData("/api/appointments/available-slots?serviceId=1&veterinarianId=2&date=bad")]
    [InlineData("/api/appointments/available-slots?date=2020-01-01")]
    [InlineData("/api/appointments?status=999")]
    [InlineData("/api/appointments?fromDate=2026-12-13&toDate=2026-12-12")]
    [InlineData("/api/veterinarians?date=2020-01-01")]
    public async Task InvalidFiltersAreBadRequests(string url)
    {
        using var owner = await fixture.ApiClientAsync(fixture.Member);
        await Get(owner, url, BadRequest);
    }

    [Fact]
    public async Task ServerOwnsPriceDurationStatusAndIdentity()
    {
        using var owner = await fixture.ApiClientAsync(fixture.Member);
        var time = await fixture.NewSlotAsync();
        object Payload(int pet) => new
        {
            petId = pet, serviceId = fixture.ServiceId, veterinarianId = fixture.VetId,
            startTime = time, price = 1, durationMinutes = 1, endTime = time,
            status = "Approved", isAdmin = true, userId = "admin", role = "Admin", ownerId = "other",
            createdAt = "2000-01-01", updatedAt = time
        };
        const string path = "/api/appointments";
        await Json(await owner.PostAsJsonAsync(path, Payload(fixture.OtherPetId)), NotFound);
        var saved = await Json(await owner.PostAsJsonAsync(path, Payload(fixture.PetId)), Created);
        Assert.Equal(200m, saved.GetProperty("price").GetDecimal());
        Assert.Equal(30, saved.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(time.AddMinutes(30), saved.GetProperty("endTime").GetDateTime());
        Assert.Equal("Pending", saved.GetProperty("status").GetString());
        Assert.True(saved.GetProperty("createdAt").GetDateTime() > DateTime.UtcNow.AddMinutes(-1));
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("updatedAt").ValueKind);
        await Json(await owner.PostAsJsonAsync(path, new { petId = -1 }), BadRequest);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConcurrentApiBookingsHaveExactlyOneWinner(bool samePet)
    {
        var time = await fixture.NewSlotAsync();
        using var client = await fixture.ApiClientAsync(fixture.Member);
        using var second = await fixture.ApiClientAsync(samePet ? fixture.Member : fixture.Other);
        var results = await Task.WhenAll(client.PostAsJsonAsync("/api/appointments", Request(time)),
            second.PostAsJsonAsync("/api/appointments", samePet ?
                Request(time, fixture.OtherVetId) : Request(time, pet: fixture.OtherPetId)));
        Assert.Single(results, r => r.StatusCode == Created);
        await Json(Assert.Single(results, r => r.StatusCode == Conflict), Conflict);
        await using var db = fixture.Open();
        Assert.Equal(1, await db.Appointments.CountAsync(a => a.StartTime == time));
    }

    [Fact]
    public async Task AppointmentScopePrecedesAllFilters()
    {
        var time = await fixture.NewSlotAsync();
        var own = await fixture.AddAppointmentAsync(AppointmentStatus.Pending, start: time);
        var other = await fixture.AddAppointmentAsync(AppointmentStatus.Approved, fixture.OtherVetId,
            fixture.OtherPetId, time);
        using var member = await fixture.ApiClientAsync(fixture.Member);
        using var admin = await fixture.ApiClientAsync(fixture.Admin);
        using var doctor = await fixture.ApiClientAsync(fixture.Vet);
        var url = $"/api/appointments?fromDate={time:yyyy-MM-dd}&toDate={time:yyyy-MM-dd}&serviceId={fixture.ServiceId}";
        Assert.Equal(2, Total(await Get(admin, url)));
        Assert.Equal(other, Id(Assert.Single(Items(await Get(admin, url + "&status=Approved")))));
        foreach (var client in new[] { member, doctor })
        {
            Assert.Equal(own, Id(Assert.Single(Items(await Get(client, url)))));
            Assert.Empty(Items(await Get(client, url + $"&petId={fixture.OtherPetId}")));
            Assert.Empty(Items(await Get(client, url + $"&veterinarianId={fixture.OtherVetId}")));
            await Get(client, $"/api/appointments/{other}", NotFound);
        }
        await Json(await doctor.PostAsync($"/api/appointments/{other}/complete", null), NotFound);
        await Json(await member.PostAsync($"/api/appointments/{other}/cancel", null), NotFound);
        await Json(await member.PostAsync($"/api/appointments/{own}/approve", null), Forbidden);
        await Json(await doctor.PostAsJsonAsync("/api/appointments", Request(time)), Forbidden);
        Assert.Equal("Pending", (await Get(admin, $"/api/appointments/{own}")).GetProperty("status").GetString());
    }

    [Fact]
    public async Task HealthEndpointsDoNotExpandVetOrOwnerAccess()
    {
        await using var db = fixture.Open();
        var visit = await fixture.AddAppointmentAsync();
        var another = await fixture.AddAppointmentAsync(vetId: fixture.OtherVetId);
        db.ExaminationRecords.AddRange(
            new ExaminationRecord { AppointmentId = visit, Findings = "First finding" },
            new ExaminationRecord { AppointmentId = another, Findings = "Second finding" });
        foreach (var vet in new[] { fixture.VetId, fixture.OtherVetId })
            db.VaccinationRecords.Add(new VaccinationRecord
            {
                VeterinarianId = vet, PetId = fixture.PetId, VaccineName = $"Dose-{vet}",
                VaccinationDate = DateOnly.FromDateTime(DateTime.Today),
                NextDoseDate = DateOnly.FromDateTime(DateTime.Today.AddDays(30))
            });
        await db.SaveChangesAsync();
        using var member = await fixture.ApiClientAsync(fixture.Member);
        using var other = await fixture.ApiClientAsync(fixture.Other);
        using var vetClient = await fixture.ApiClientAsync(fixture.Vet);
        using var admin = await fixture.ApiClientAsync(fixture.Admin);
        var url = $"/api/pets/{fixture.PetId}";
        foreach (var suffix in new[] { "", "/vaccinations", "/examinations", "/health-history" })
            await Get(other, url + suffix, NotFound);
        foreach (var suffix in new[] { "", "/health-history" })
            await Get(vetClient, url + suffix, Forbidden);
        foreach (var client in new[] { admin, member })
        {
            Assert.Equal(fixture.PetId, Id(await Get(client, url)));
            Assert.Equal(2, Total(await Get(client, url + "/vaccinations")));
            Assert.Equal(2, Total(await Get(client, url + "/examinations")));
            var history = await Get(client, url + "/health-history");
            Assert.Equal(2, history.GetProperty("examinations").GetArrayLength());
            Assert.Equal(2, history.GetProperty("upcoming").GetArrayLength());
        }
        var dose = Assert.Single(Items(await Get(vetClient, url + "/vaccinations")));
        Assert.Equal($"Dose-{fixture.VetId}", dose.GetProperty("vaccineName").GetString());
        var exam = Assert.Single(Items(await Get(vetClient, url + "/examinations")));
        Assert.Equal(visit, exam.GetProperty("appointmentId").GetInt32());
    }

    [Fact]
    public async Task RejectAndCompleteHonorSameStateMachine()
    {
        using var staff = await fixture.ApiClientAsync(fixture.Admin);
        using var owner = await fixture.ApiClientAsync(fixture.Member);
        var pending = await fixture.AddAppointmentAsync(AppointmentStatus.Pending);
        var approved = await fixture.AddAppointmentAsync(AppointmentStatus.Approved);
        var path = $"/api/appointments/{pending}";
        await Json(await staff.PostAsJsonAsync(path + "/reject", new { rejectionReason = " " }), BadRequest);
        await Json(await staff.PostAsync(path + "/complete", null), Conflict);
        Assert.Equal(NoContent, (await staff.PostAsJsonAsync(path + "/reject",
            new { rejectionReason = "Takvim" })).StatusCode);
        Assert.Equal("Takvim", (await Get(owner, path)).GetProperty("rejectionReason").GetString());
        await Json(await staff.PostAsync(path + "/approve", null), Conflict);
        var completed = $"/api/appointments/{approved}";
        Assert.Equal(NoContent, (await staff.PostAsync(completed + "/complete", null)).StatusCode);
        Assert.Equal("Completed", (await Get(owner, completed)).GetProperty("status").GetString());
        await Json(await owner.PostAsync(completed + "/cancel", null), Conflict);
    }

    [Fact]
    public async Task InactiveVetCannotLoginAndExistingTokenLosesAccess()
    {
        using var client = await fixture.ClientAsync();
        await Json(await fixture.RequestTokenAsync(client, fixture.InactiveVet), Forbidden);
        using var vet = await fixture.ApiClientAsync(fixture.Vet);
        await using var db = fixture.Open();
        var current = await db.Veterinarians.SingleAsync(v => v.Id == fixture.VetId);
        current.IsActive = false;
        await db.SaveChangesAsync();
        try
        {
            await Get(vet, "/api/appointments", Forbidden);
            await Json(await vet.PostAsync("/api/appointments/1/approve", null), Forbidden);
        }
        finally
        {
            current.IsActive = true;
            await db.SaveChangesAsync();
        }
    }

    [Theory]
    [InlineData("lockout")]
    [InlineData("unconfirmed")]
    [InlineData("two-factor")]
    public async Task BearerHonorsCurrentIdentityAccountState(string state)
    {
        using var client = await fixture.ApiClientAsync(fixture.Other);
        await using var db = fixture.Open();
        var account = await db.Users.SingleAsync(u => u.Email == fixture.Other.Identity!.Name);
        account.LockoutEnd = state == "lockout" ? DateTimeOffset.UtcNow.AddMinutes(2) : null;
        account.EmailConfirmed = state != "unconfirmed";
        account.TwoFactorEnabled = state == "two-factor";
        await db.SaveChangesAsync();
        try
        {
            await Get(client, "/api/pets", Forbidden);
            await Json(await fixture.RequestTokenAsync(client, fixture.Other), Unauthorized);
        }
        finally
        {
            account.LockoutEnd = null;
            account.EmailConfirmed = true;
            account.TwoFactorEnabled = false;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task WrongPasswordFailsAndStampChangeInvalidatesIssuedToken()
    {
        using var client = await fixture.ApiClientAsync(fixture.Other);
        var email = fixture.Other.Identity!.Name;
        await Json(await client.PostAsJsonAsync("/api/auth/token", new
        {
            email, password = Guid.NewGuid().ToString("N")
        }), Unauthorized);
        await using var db = fixture.Open();
        var account = await db.Users.SingleAsync(u => u.Email == email);
        account.SecurityStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync();
        await Get(client, "/api/pets", Forbidden);
        using var renewed = await fixture.ApiClientAsync(fixture.Other);
        await Get(renewed, "/api/pets");
    }

    [Fact]
    public async Task ProductionDoesNotIssueBearerToDevelopmentSeed()
    {
        var secret = Guid.NewGuid().ToString("N") + "Az1!";
        const string email = "local-api@example.test";
        using var dev = fixture.EnvironmentClient("Development", email, secret);
        using var prod = fixture.EnvironmentClient("Production", "", "");
        var credentials = new { email, password = secret };
        using var development = await dev.PostAsJsonAsync("/api/auth/token", credentials);
        Assert.Equal(OK, development.StatusCode);
        await Json(await prod.PostAsJsonAsync("/api/auth/token", credentials), Unauthorized);
        var registration = await prod.PostAsJsonAsync("/api/auth/register", new { });
        Assert.Contains(registration.StatusCode, new[] { NotFound, MethodNotAllowed });
        await Json(registration, registration.StatusCode);
        await Get(prod, "http://localhost/api/services", BadRequest);
    }
}
