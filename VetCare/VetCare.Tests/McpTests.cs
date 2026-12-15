using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using VetCare.Models;
using VetCare.Services;
using Xunit;

namespace VetCare.Tests;

[Trait("Category", "McpProtocol")]
public sealed class McpTests(AppointmentFixture fixture) : IClassFixture<AppointmentFixture>
{
    private const string Slots = "get_available_appointment_slots";
    private const string Vaccines = "get_pet_vaccination_schedule";
    private const string Create = "create_appointment";

    private static Task<McpClient> Connect(HttpClient http) =>
        McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(http.BaseAddress!, "mcp"),
            TransportMode = HttpTransportMode.StreamableHttp
        }, http), new McpClientOptions { ProtocolVersion = "2026-07-28" });

    private Dictionary<string, object?> SlotArgs(DateTime time) => new()
    {
        ["serviceId"] = fixture.ServiceId, ["veterinarianId"] = fixture.VetId,
        ["date"] = time.ToString("yyyy-MM-dd")
    };

    private Dictionary<string, object?> Booking(DateTime time, int? pet = null) => new()
    {
        ["petId"] = pet ?? fixture.PetId, ["serviceId"] = fixture.ServiceId,
        ["veterinarianId"] = fixture.VetId, ["startTime"] = time.ToString("yyyy-MM-ddTHH:mm:ss")
    };

    private static Dictionary<string, object?> Pet(int id) => new() { ["petId"] = id };

    private static JsonElement Data(CallToolResult result, string? error = null)
    {
        Assert.Equal(error != null, result.IsError == true);
        Assert.True(result.StructuredContent.HasValue);
        var json = result.StructuredContent.Value;
        if (error != null) Assert.Equal(error, json.GetProperty("code").GetString());
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        foreach (var field in new[] { "userId", "ownerId", "password", "securityStamp", "concurrencyStamp",
            "accessToken", "Bearer ", "connectionString", "stackTrace", "SqlException", "@example.test", "PrivateMarker" })
        {
            Assert.False(json.GetRawText().Contains(field, StringComparison.OrdinalIgnoreCase), field);
            Assert.False(text.Contains(field, StringComparison.OrdinalIgnoreCase), field);
        }
        return json;
    }

    [Fact]
    public async Task DiscoveryShowsOnlyThreeToolsAndCorrectInputSchemas()
    {
        using var http = await fixture.ApiClientAsync(fixture.Member);
        await using var client = await Connect(http);
        var tools = await client.ListToolsAsync();
        Assert.Equal("2026-07-28", client.NegotiatedProtocolVersion);
        Assert.Null(client.SessionId);
        Assert.Equal(3, tools.Count);
        void Check(string name, params string[] required)
        {
            var tool = Assert.Single(tools, t => t.Name == name);
            var schema = tool.JsonSchema;
            var properties = schema.GetProperty("properties");
            Assert.Equal(required.Order(), schema.GetProperty("required").EnumerateArray()
                .Select(x => x.GetString()).Order());
            Assert.Equal(required.Length + (name == Create ? 1 : 0), properties.EnumerateObject().Count());
            foreach (var key in required)
                Assert.Equal(key.EndsWith("Id") ? "integer" : "string",
                    properties.GetProperty(key).GetProperty("type").GetString());
            var annotation = tool.ProtocolTool.Annotations!;
            Assert.Equal(name != Create, annotation.ReadOnlyHint);
            if (name == Create)
            {
                Assert.Equal("string", properties.GetProperty("ownerNotes").GetProperty("type").GetString());
                Assert.False(annotation.IdempotentHint);
            }
        }
        Check(Slots, "serviceId", "veterinarianId", "date");
        Check(Vaccines, "petId");
        Check(Create, "petId", "serviceId", "veterinarianId", "startTime");
    }

    [Fact]
    public async Task BookableTimeUsesClinicHoursAndServiceDuration()
    {
        var time = await fixture.NewSlotAsync();
        using var http = await fixture.ApiClientAsync(fixture.Member);
        await using var client = await Connect(http);
        var info = Data(await client.CallToolAsync(Slots, SlotArgs(time)));
        Assert.Equal("Kontrol", info.GetProperty("serviceName").GetString());
        Assert.Equal(200m, info.GetProperty("price").GetDecimal());
        var slots = info.GetProperty("availableSlots").EnumerateArray().ToArray();
        Assert.Contains(slots, s => s.GetProperty("startTime").GetDateTime() == time &&
            s.GetProperty("endTime").GetDateTime() == time.AddMinutes(30));
        Assert.DoesNotContain(slots, s => s.GetProperty("startTime").GetDateTime().Hour == 12);
    }

    [Theory]
    [InlineData("date", "bad")]
    [InlineData("date", "2020-01-01")]
    [InlineData("date", "2099-01-01")]
    [InlineData("serviceId", 0)]
    [InlineData("veterinarianId", -1)]
    public async Task InvalidSlotArgumentsAreErrors(string field, object value)
    {
        using var http = await fixture.ApiClientAsync(fixture.Member);
        await using var client = await Connect(http);
        var args = SlotArgs(DateTime.Today);
        args[field] = value;
        Data(await client.CallToolAsync(Slots, args), "InvalidInput");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InactiveOrUnassignedServiceHasNoSlots(bool inactive)
    {
        var time = await fixture.NewSlotAsync();
        await using var db = fixture.Open();
        var service = new Service
        {
            IsActive = !inactive, Name = "Unavailable", DurationMinutes = 15,
            ClinicId = db.Clinics.Single().Id
        };
        db.Services.Add(service);
        if (inactive)
            db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = fixture.VetId, Service = service });
        await db.SaveChangesAsync();
        var args = SlotArgs(time);
        args["serviceId"] = service.Id;
        using var http = await fixture.ApiClientAsync(fixture.Member);
        await using var client = await Connect(http);
        var data = Data(await client.CallToolAsync(Slots, args));
        Assert.Empty(data.GetProperty("availableSlots").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("serviceName").ValueKind);
    }

    [Fact]
    public async Task DoseDatesAreRecordBasedAndVeterinarianSeesOnlyOwnRecords()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        await using var db = fixture.Open();
        var pet = new Pet
        {
            Name = "Demo", OwnerId = fixture.Member.FindFirstValue(ClaimTypes.NameIdentifier)!,
            Species = "Kedi", Breed = "Test", Weight = 4, BirthDate = today.AddYears(-2)
        };
        foreach (int? offset in new int?[] { null, -1, 0, 30, 31 })
            db.VaccinationRecords.Add(new VaccinationRecord
            {
                Pet = pet, VeterinarianId = offset == 0 ? fixture.VetId : fixture.OtherVetId,
                VaccineName = "Demo", VaccinationDate = today.AddDays(-20),
                NextDoseDate = offset.HasValue ? today.AddDays(offset.Value) : null, Notes = "PrivateMarker"
            });
        await db.SaveChangesAsync();
        foreach (var user in new[] { fixture.Member, fixture.Admin, fixture.Vet })
        {
            using var http = await fixture.ApiClientAsync(user);
            await using var client = await Connect(http);
            var result = Data(await client.CallToolAsync(Vaccines, Pet(pet.Id)));
            Assert.Equal("Demo", result.GetProperty("petName").GetString());
            Assert.Equal("Kedi", result.GetProperty("species").GetString());
            var records = result.GetProperty("vaccinationHistory");
            if (user == fixture.Vet)
            {
                Assert.Single(records.EnumerateArray());
                Assert.Equal(today, records[0].GetProperty("nextDoseDate").Deserialize<DateOnly>());
                continue;
            }
            Assert.Equal(5, records.GetArrayLength());
            Assert.Equal(3, result.GetProperty("upcomingVaccinations").GetArrayLength());
            Assert.Single(result.GetProperty("overdueVaccinations").EnumerateArray());
            Assert.Equal(new[] { "Planlandı", "Yaklaşıyor", "Yaklaşıyor", "Tarihi Geçmiş", "Belirtilmedi" }.Order(),
                records.EnumerateArray().Select(x => x.GetProperty("status").GetString()).Order());
        }
    }

    [Fact]
    public async Task MissingAndForeignAnimalsAreIndistinguishable()
    {
        using var http = await fixture.ApiClientAsync(fixture.Member);
        await using var client = await Connect(http);
        var denied = Data(await client.CallToolAsync(Vaccines, Pet(fixture.OtherPetId)), "NotFound");
        var unknown = Data(await client.CallToolAsync(Vaccines, Pet(int.MaxValue)), "NotFound");
        Assert.Equal(unknown.GetRawText(), denied.GetRawText());
        Data(await client.CallToolAsync(Vaccines, Pet(0)), "InvalidInput");
    }

    [Fact]
    public async Task ParallelRequestsDoNotShareIdentity()
    {
        using var first = await fixture.ApiClientAsync(fixture.Member);
        using var second = await fixture.ApiClientAsync(fixture.Other);
        await using var a = await Connect(first);
        await using var b = await Connect(second);
        async Task Check(McpClient client, int id, bool own)
        {
            var data = Data(await client.CallToolAsync(Vaccines, Pet(id)), own ? null : "NotFound");
            if (own) Assert.Equal(id, data.GetProperty("petId").GetInt32());
        }
        await Task.WhenAll(Check(a, fixture.PetId, true), Check(b, fixture.PetId, false),
            Check(a, fixture.OtherPetId, false), Check(b, fixture.OtherPetId, true));
    }

    [Fact]
    public async Task VeterinarianCannotDiscoverOrInvokeBooking()
    {
        using var http = await fixture.ApiClientAsync(fixture.Vet);
        await using var client = await Connect(http);
        Assert.Equal(Vaccines, Assert.Single(await client.ListToolsAsync()).Name);
        var time = await fixture.NewSlotAsync();
        try
        {
            var denied = await client.CallToolAsync(Create, Booking(time));
            Assert.True(denied.IsError);
        }
        catch (McpProtocolException ex)
        {
            Assert.Contains(ex.ErrorCode, new[] { McpErrorCode.InvalidRequest, McpErrorCode.InvalidParams,
                McpErrorCode.MethodNotFound });
        }
        await using var db = fixture.Open();
        Assert.False(await db.Appointments.AnyAsync(a => a.StartTime == time));
    }

    [Theory]
    [InlineData("Z")]
    [InlineData("+03:00")]
    [InlineData("past")]
    [InlineData("notes")]
    public async Task BookingInputMatchesRestContract(string kind)
    {
        var args = Booking(kind == "past" ? DateTime.Today.AddDays(-1) : await fixture.NewSlotAsync());
        if (kind == "notes") args["ownerNotes"] = new string('x', 501);
        if (kind is "Z" or "+03:00") args["startTime"] += kind;
        using var http = await fixture.ApiClientAsync(fixture.Member);
        await using var client = await Connect(http);
        Data(await client.CallToolAsync(Create, args), "InvalidInput");
    }

    [Fact]
    public async Task CannotBookForForeignPet()
    {
        using var http = await fixture.ApiClientAsync(fixture.Member);
        await using var client = await Connect(http);
        var args = Booking(await fixture.NewSlotAsync(), fixture.OtherPetId);
        args["isAdmin"] = true;
        args["role"] = "Admin";
        args["ownerId"] = fixture.Other.Identity!.Name;
        Data(await client.CallToolAsync(Create, args), "NotFound");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreatedBookingIsPendingInSqlRestAndMvcAndCannotBeBookedAgain(bool admin)
    {
        var time = await fixture.NewSlotAsync();
        var args = Booking(time);
        args["price"] = 0;
        args["durationMinutes"] = 1;
        args["status"] = "Approved";
        args["ownerNotes"] = "PrivateMarker";
        using var http = await fixture.ApiClientAsync(admin ? fixture.Admin : fixture.Member);
        await using var client = await Connect(http);
        var result = Data(await client.CallToolAsync(Create, args));
        Assert.True(result.GetProperty("success").GetBoolean());
        var id = result.GetProperty("appointmentId").GetInt32();
        Assert.Equal("Pending", result.GetProperty("status").GetString());
        Assert.Equal(time.AddMinutes(30), result.GetProperty("endTime").GetDateTime());
        await using var db = fixture.Open();
        var row = await db.Appointments.SingleAsync(a => a.Id == id);
        Assert.Equal(AppointmentStatus.Pending, row.Status);
        Assert.Equal(200m, row.Price);
        Assert.Equal(30, row.DurationMinutes);
        Assert.Equal(fixture.PetId, row.PetId);
        Assert.Null(row.UpdatedAt);
        Assert.True(row.CreatedAt > DateTime.UtcNow.AddMinutes(-2));
        var rest = await http.GetFromJsonAsync<JsonElement>($"/api/appointments/{id}");
        Assert.Equal("Pending", rest.GetProperty("status").GetString());
        using var mvc = await fixture.ClientAsync(fixture.Member);
        Assert.Contains("PrivateMarker", await mvc.GetStringAsync($"/Appointments/Details/{id}"));
        var url = $"/Appointments/Slots?serviceId={fixture.ServiceId}&veterinarianId={fixture.VetId}&date={time:yyyy-MM-dd}";
        Assert.DoesNotContain("10:00", await mvc.GetStringAsync(url));
        var info = Data(await client.CallToolAsync(Slots, SlotArgs(time)));
        Assert.DoesNotContain(info.GetProperty("availableSlots").EnumerateArray(),
            slot => slot.GetProperty("startTime").GetDateTime() == time);
        Data(await client.CallToolAsync(Create, args), "SlotUnavailable");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentMcpAndMcpOrRestHaveOneWinner(bool useRest)
    {
        var time = await fixture.NewSlotAsync();
        using var http = await fixture.ApiClientAsync(fixture.Member);
        using var other = await fixture.ApiClientAsync(fixture.Other);
        await using var first = await Connect(http);
        await using var second = await Connect(other);
        var args = Booking(time, fixture.OtherPetId);
        async Task<bool> Compete()
        {
            if (!useRest) return (await second.CallToolAsync(Create, args)).IsError != true;
            using var response = await other.PostAsJsonAsync("/api/appointments", args);
            Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
            return response.StatusCode == HttpStatusCode.Created;
        }

        var rival = Compete();
        var created = await first.CallToolAsync(Create, Booking(time));
        Assert.NotEqual(await rival, created.IsError != true);
        await using var db = fixture.Open();
        Assert.Equal(1, await db.Appointments.CountAsync(a => a.StartTime == time));
    }

    [Theory]
    [InlineData("anonymous", 401)]
    [InlineData("invalid", 401)]
    [InlineData("expired", 401)]
    [InlineData("cookie", 401)]
    [InlineData("origin", 403)]
    [InlineData("host", 403)]
    [InlineData("http", 403)]
    [InlineData("size", 413)]
    [InlineData("production", 404)]
    public async Task TransportRejectsUnsafeRequests(string kind, int expected)
    {
        using var http = kind switch
        {
            "production" => fixture.EnvironmentClient("Production", "", ""),
            "cookie" => await fixture.ClientAsync(fixture.Admin),
            "anonymous" or "invalid" => await fixture.ClientAsync(),
            _ => await fixture.ApiClientAsync(fixture.Member)
        };
        if (kind == "invalid") http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid");
        if (kind == "expired")
        {
            var protector = fixture.Services.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>()
                .Get(IdentityConstants.BearerScheme).BearerTokenProtector;
            var ticket = protector.Unprotect(http.DefaultRequestHeaders.Authorization!.Parameter!)!;
            ticket.Properties.ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", protector.Protect(ticket));
        }
        if (kind == "host") http.DefaultRequestHeaders.Host = "foreign.example";
        if (kind == "origin") http.DefaultRequestHeaders.Add("Origin", "https://foreign.example");
        using var body = new StringContent(kind == "size" ? new string('x', 65537) : "{}",
            System.Text.Encoding.UTF8, "application/json");
        using var response = await http.PostAsync(kind == "http" ? "http://localhost/mcp" : "/mcp", body);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Null(response.Headers.Location);
        if (kind != "production") Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("passive")]
    [InlineData("stamp")]
    [InlineData("role")]
    [InlineData("unconfirmed")]
    [InlineData("locked")]
    public async Task EveryRequestRevalidatesAccount(string kind)
    {
        using var http = await fixture.ApiClientAsync(fixture.Vet);
        await using var client = await Connect(http);
        Assert.Single(await client.ListToolsAsync());
        await using var db = fixture.Open();
        var vet = await db.Veterinarians.Include(x => x.User).SingleAsync(x => x.Id == fixture.VetId);
        var user = vet.User;
        var stamp = user.SecurityStamp;
        var role = await db.UserRoles.SingleAsync(r => r.UserId == user.Id);
        switch (kind)
        {
            case "passive": vet.IsActive = false; break;
            case "stamp": user.SecurityStamp = Guid.NewGuid().ToString(); break;
            case "role": db.UserRoles.Remove(role); break;
            case "unconfirmed": user.EmailConfirmed = false; break;
            case "locked": user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10); break;
        }
        await db.SaveChangesAsync();
        try
        {
            using var denied = await http.PostAsJsonAsync("/mcp", new { });
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }
        finally
        {
            vet.IsActive = true;
            user.SecurityStamp = stamp;
            user.EmailConfirmed = true;
            user.LockoutEnd = null;
            if (kind == "role") db.UserRoles.Add(role);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task SensitiveArgumentsAndBearerAreAbsentFromServerLogs()
    {
        using var http = await fixture.ApiClientAsync(fixture.Member);
        var probe = new LogProbe(http.DefaultRequestHeaders.Authorization!.Parameter!);
        fixture.Services.GetRequiredService<ILoggerFactory>().AddProvider(probe);
        await using var client = await Connect(http);
        var args = Booking(await fixture.NewSlotAsync());
        args["ownerNotes"] = "PrivateMarker";
        Data(await client.CallToolAsync(Create, args));
        Data(await client.CallToolAsync(Create, args), "SlotUnavailable");
        Data(await client.CallToolAsync(Vaccines, Pet(fixture.PetId)));
        Assert.True(probe.Observed);
        Assert.False(probe.Leaked);
    }

    // Yalnızca eşleşme sonucunu sakla. Hata durumunda da log içeriğini yazdırma.
    private sealed class LogProbe(string bearer) : ILoggerProvider, ILogger
    {
        public bool Leaked { get; private set; }
        public bool Observed { get; private set; }
        public ILogger CreateLogger(string categoryName) => this;
        public bool IsEnabled(LogLevel level) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public void Dispose() { }

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Observed = true;
            var text = formatter(state, exception) + exception?.Message;
            if (text.Contains(bearer) || text.Contains("PrivateMarker") || text.Contains("vaccinationHistory"))
                Leaked = true;
        }
    }
}

[Trait("Category", "McpService")]
public sealed class McpServiceTests(AppointmentFixture fixture) : IClassFixture<AppointmentFixture>
{
    [Fact]
    public async Task ServiceMetadataRequiresActiveAssignment()
    {
        await using var db = fixture.Open();
        var appointments = new AppointmentService(db);
        var info = await appointments.GetBookingInfoAsync(fixture.ServiceId, fixture.VetId, default);
        Assert.Equal("Kontrol", info?.ServiceName);
        Assert.Null(await appointments.GetBookingInfoAsync(fixture.ServiceId, fixture.InactiveVetId, default));
        Assert.Null(await appointments.GetBookingInfoAsync(fixture.UnassignedId, fixture.VetId, default));
    }

    [Fact]
    public async Task CreationResultKeepsOriginalStateAfterApproval()
    {
        var start = await fixture.NewSlotAsync();
        await using var db = fixture.Open();
        var service = new AppointmentService(db);
        var result = await service.CreateAsync(fixture.Member, fixture.PetId, fixture.VetId,
            fixture.ServiceId, start, null);
        Assert.True(result.Success);
        var created = Assert.IsType<VetCare.DTOs.AppointmentDetailDto>(result.Created);
        var approved = await service.ChangeStatusAsync(fixture.Vet, created.Id,
            AppointmentStatus.Pending, AppointmentStatus.Approved);
        Assert.True(approved.Success);
        Assert.Equal("Pending", created.Status);
        Assert.Equal(AppointmentStatus.Approved,
            (await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == created.Id)).Status);
    }
}
