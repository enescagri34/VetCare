using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VetCare.Models;
using Xunit;

namespace VetCare.Tests;

public sealed class AssistantTests(AppointmentFixture f) : IClassFixture<AppointmentFixture>
{
    private async Task<HttpClient> MemberAsync(bool connect = true)
    {
        var c = await f.ClientAsync(f.Member);
        if (connect)
        {
            using var response = await f.ConnectAssistantAsync(c);
            Assert.Equal("/Dashboard?assistant=open", response.Headers.Location?.OriginalString);
        }
        c.DefaultRequestHeaders.Add("RequestVerificationToken", await AppointmentFixture.TokenAsync(c));
        return c;
    }

    private static async Task<JsonElement> Talk(HttpClient c, object input)
    {
        using var response = await c.PostAsJsonAsync("/assistant/talk", input);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        foreach (var key in new[] { "Bearer ", "accessToken", "password", "apiKey", "@example.test", "PrivateMarker", "securityStamp" })
            Assert.DoesNotContain(key, result.GetRawText(), StringComparison.OrdinalIgnoreCase);
        return result;
    }

    [Fact]
    public async Task DiscoveryAndDemoWithoutKey()
    {
        using var c = await MemberAsync();
        var result = await Talk(c, new { action = "open" });
        Assert.Equal(JsonValueKind.Null, result.GetProperty("provider").ValueKind);
        Assert.Equal(3, result.GetProperty("tools").GetArrayLength());
        Assert.Contains("get_pet_vaccination_schedule", result.GetRawText());
        Assert.Contains("get_available_appointment_slots", result.GetRawText());
        Assert.Contains("create_appointment", result.GetRawText());
        Assert.True((await Talk(c, new { action = "ask", message = "Aşı takvimim" })).GetProperty("demo").GetBoolean());
    }

    [Fact]
    public async Task VaccinationsExcludePrivateFields()
    {
        await using var db = f.Open();
        db.VaccinationRecords.Add(new VaccinationRecord { PetId = f.PetId, VeterinarianId = f.VetId,
            VaccineName = "Karma", VaccinationDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-10)),
            NextDoseDate = DateOnly.FromDateTime(DateTime.Today.AddDays(12)), Notes = "PrivateMarker" });
        await db.SaveChangesAsync();
        using var c = await MemberAsync();
        var trace = (await Talk(c, new { action = "vaccines", petId = f.PetId })).GetProperty("trace");
        Assert.True(trace.GetProperty("success").GetBoolean());
        Assert.Contains("Karma", trace.GetProperty("result").GetProperty("upcomingVaccinations").GetRawText());
        Assert.True(trace.GetProperty("elapsedMs").GetInt64() >= 0);
    }

    [Fact]
    public async Task ForeignPetCannotReachTool()
    {
        using var c = await MemberAsync();
        var denied = await Talk(c, new { action = "vaccines", petId = f.OtherPetId });
        Assert.True(denied.TryGetProperty("error", out _));
        Assert.False(denied.TryGetProperty("trace", out _));
        Assert.DoesNotContain("Boncuk", denied.GetRawText());
    }

    [Fact]
    public async Task CookieOnlyAndCrossSessionAreRejected()
    {
        using var a = await MemberAsync();
        using var b = await MemberAsync(false);
        Assert.True((await Talk(b, new { action = "open" })).GetProperty("login").GetBoolean());
        Assert.True((await Talk(a, new { action = "open" })).TryGetProperty("tools", out _));
        await Talk(a, new { action = "close" });
        Assert.True((await Talk(a, new { action = "open" })).GetProperty("login").GetBoolean());
    }

    [Fact]
    public async Task RequiresAntiforgeryAndMemberRole()
    {
        using var c = await f.ClientAsync(f.Member);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/assistant/talk", new { action = "confirm" })).StatusCode);
        using var admin = await f.ClientAsync(f.Admin);
        using var denied = await f.ConnectAssistantAsync(admin);
        Assert.NotEqual("/Dashboard?assistant=open", denied.Headers.Location?.OriginalString);
        Assert.DoesNotContain("vc-panel", await admin.GetStringAsync("/Admin"));
    }

    private object Slots(DateTime day) => new { action = "slots", petId = f.PetId, serviceId = f.ServiceId,
        veterinarianId = f.VetId, date = day.ToString("yyyy-MM-dd") };
    private object Select(DateTime day) => new { action = "select", petId = f.PetId, serviceId = f.ServiceId,
        veterinarianId = f.VetId, startTime = day.ToString("yyyy-MM-ddTHH:mm:ss") };

    private async Task<string> Prepare(HttpClient c, DateTime day)
    {
        var slots = await Talk(c, Slots(day));
        var trace = slots.GetProperty("trace");
        Assert.Equal("get_available_appointment_slots", trace.GetProperty("tool").GetString());
        Assert.Contains(day.ToString("yyyy-MM-ddTHH:mm:ss"), trace.GetProperty("result").GetRawText());
        var summary = await Talk(c, Select(day));
        Assert.Equal(200, summary.GetProperty("summary").GetProperty("price").GetDecimal());
        return summary.GetProperty("confirmation").GetString()!;
    }

    [Fact]
    public async Task DirectCreateAndUnlistedSlotAreBlocked()
    {
        using var c = await MemberAsync();
        var day = await f.NewSlotAsync();
        foreach (var request in new object[] { new { action = "create_appointment" },
            new { action = "confirm", confirmation = "invalid" }, Select(day) })
            Assert.True((await Talk(c, request)).TryGetProperty("error", out _));
        await Talk(c, Slots(day));
        Assert.True((await Talk(c, Select(day.AddMinutes(2)))).TryGetProperty("error", out _));
        await using var db = f.Open();
        Assert.False(await db.Appointments.AnyAsync(a => a.StartTime == day));
    }

    [Fact]
    public async Task OneExplicitApprovalCreatesOnePendingRowForOriginalSelection()
    {
        using var c = await MemberAsync();
        var day = await f.NewSlotAsync();
        var confirmation = await Prepare(c, day);
        await using var db = f.Open();
        Assert.False(await db.Appointments.AnyAsync(a => a.StartTime == day));
        var body = new { action = "confirm", confirmation, petId = f.OtherPetId, startTime = day.AddHours(1) };
        using var otherSession = await MemberAsync();
        Assert.True((await Talk(otherSession, body)).TryGetProperty("error", out _));
        var replies = await Task.WhenAll(Talk(c, body), Talk(c, body));
        var trace = Assert.Single(replies, r => r.TryGetProperty("trace", out _)).GetProperty("trace");
        Assert.True(trace.GetProperty("success").GetBoolean());
        Assert.Equal("create_appointment", trace.GetProperty("tool").GetString());
        Assert.Single(replies, r => r.TryGetProperty("error", out _));
        var row = await db.Appointments.SingleAsync(a => a.StartTime == day);
        Assert.Equal(f.PetId, row.PetId);
        Assert.Equal(AppointmentStatus.Pending, row.Status);
    }

    [Fact]
    public async Task ConflictIsReportedWithoutRetry()
    {
        using var c = await MemberAsync();
        var day = await f.NewSlotAsync();
        var confirmation = await Prepare(c, day);
        await f.AddAppointmentAsync(AppointmentStatus.Approved, start: day);
        var trace = (await Talk(c, new { action = "confirm", confirmation })).GetProperty("trace");
        Assert.False(trace.GetProperty("success").GetBoolean());
        Assert.Contains("SlotUnavailable", trace.GetRawText());
    }

    [Fact]
    public async Task ClearInvalidatesApproval()
    {
        using var c = await MemberAsync();
        var confirmation = await Prepare(c, await f.NewSlotAsync());
        await Talk(c, new { action = "clear" });
        Assert.True((await Talk(c, new { action = "confirm", confirmation })).TryGetProperty("error", out _));
    }

    private sealed class FutureClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow.AddHours(1);
    }

    [Fact]
    public async Task ExpiredBearerRequiresReauthentication()
    {
        using var c = await MemberAsync();
        var settings = f.Services.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>().Get(IdentityConstants.BearerScheme);
        var original = settings.TimeProvider;
        try
        {
            settings.TimeProvider = new FutureClock();
            Assert.True((await Talk(c, new { action = "open" })).GetProperty("login").GetBoolean());
        }
        finally { settings.TimeProvider = original; }
    }
}
