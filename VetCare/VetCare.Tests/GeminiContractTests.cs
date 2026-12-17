using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VetCare.Assistant;
using Xunit;

namespace VetCare.Tests;

// Yalnız uzak Gemini HTTP yanıtı denetimli. REST, MCP ve SQL gerçek test uygulamasını kullanır.
public sealed class GeminiContractTests : IAsyncLifetime
{
    private readonly AppointmentFixture f = new();
    private readonly GeminiHandler handler = new();
    private HttpClient client = null!;

    private sealed class GeminiHandler : HttpMessageHandler, IGeminiKey
    {
        public readonly string Key = Guid.NewGuid().ToString("N");
        public string Read() => Key;
        public string Tool { get; set; } = "get_pet_vaccination_schedule";
        public object Args { get; set; } = new { pet = "pet1", nextDose = true };
        public string Body { get; private set; } = "";
        public bool CorrectHeaders { get; private set; }
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public Func<HttpResponseMessage>? Respond { get; set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            CorrectHeaders = request.Headers.Authorization == null && !request.Headers.Contains("Cookie")
                && request.Headers.GetValues("x-goog-api-key").Single() == Key
                && request.RequestUri?.AbsoluteUri == "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent";
            Body = await request.Content!.ReadAsStringAsync(ct);
            if (Respond != null) return Respond();
            var part = new { functionCall = new { name = Tool, args = Args } };
            return new HttpResponseMessage(Status) { Content = JsonContent.Create(new {
                candidates = new[] { new { content = new { parts = new[] { part } } } } }) };
        }
    }

    public async Task InitializeAsync()
    {
        f.ConfigureTestServices = services =>
        {
            services.AddSingleton<IGeminiKey>(handler);
            services.AddHttpClient("Gemini").ConfigurePrimaryHttpMessageHandler(() => handler);
        };
        await f.InitializeAsync();
        client = await f.ClientAsync(f.Member);
        using var connect = await f.ConnectAssistantAsync(client);
        client.DefaultRequestHeaders.Add("RequestVerificationToken", await AppointmentFixture.TokenAsync(client));
    }

    private async Task<JsonElement> Ask(string message)
    {
        using var response = await client.PostAsJsonAsync("/assistant/talk", new { action = "ask", message });
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.DoesNotContain(handler.Key, result.GetRawText());
        return result;
    }

    [Fact]
    public async Task OnlyAliasesAndVocabularyLeaveServer()
    {
        var result = await Ask("Pati'nin bir sonraki aşısı ne zaman? PrivateMarker owner@example.test");
        Assert.True(handler.CorrectHeaders);
        foreach (var secret in new[] { "Pati", "owner@example.test", "PrivateMarker", handler.Key, "Bearer ", "vaccinationHistory" })
            Assert.DoesNotContain(secret, handler.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("pet1", handler.Body);
        Assert.Contains("functionDeclarations", handler.Body);
        Assert.True(result.GetProperty("trace").GetProperty("success").GetBoolean());
    }

    [Theory]
    [InlineData("get_available_appointment_slots")]
    [InlineData("create_appointment")]
    public async Task BookingIntentOnlyDiscoversSlots(string tool)
    {
        var day = await f.NewSlotAsync();
        handler.Tool = tool;
        handler.Args = new { pet = "pet1", service = "service2", vet = "vet3", date = "day1", confirmation = "forged" };
        var result = await Ask($"Pati için Kontrol, vet Test, {day:yyyy-MM-dd} randevu oluştur");
        Assert.DoesNotContain(day.ToString("yyyy-MM-dd"), handler.Body);
        Assert.Equal("get_available_appointment_slots", result.GetProperty("trace").GetProperty("tool").GetString());
        await using var db = f.Open();
        Assert.Empty(db.Appointments);
        if (tool == "create_appointment")
        {
            using var summary = await client.PostAsJsonAsync("/assistant/talk", new {
                action = "select", petId = f.PetId, serviceId = f.ServiceId, veterinarianId = f.VetId,
                startTime = day.ToString("yyyy-MM-ddTHH:mm:ss") });
            var selection = await summary.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Empty(db.Appointments);
            using var approved = await client.PostAsJsonAsync("/assistant/talk", new {
                action = "confirm", confirmation = selection.GetProperty("confirmation").GetString() });
            var saved = await approved.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("create_appointment", saved.GetProperty("trace").GetProperty("tool").GetString());
            Assert.Equal(VetCare.Models.AppointmentStatus.Pending, Assert.Single(db.Appointments).Status);
        }
    }

    [Fact]
    public async Task UnknownFunctionCannotExecute()
    {
        handler.Tool = "delete_appointment";
        Assert.True((await Ask("Randevu oluştur")).TryGetProperty("error", out _));
    }

    [Fact]
    public async Task InventedPetNeedsUserSelection()
    {
        handler.Args = new { pet = "pet999" };
        Assert.Equal("vaccines", (await Ask("Aşı takvimimi göster")).GetProperty("prompt").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task ProviderErrorFallsBackToRealMcp(HttpStatusCode status)
    {
        handler.Status = status;
        var failed = await Ask("Aşı takvimimi göster");
        Assert.True(failed.GetProperty("demo").GetBoolean());
        Assert.Equal((int)status, failed.GetProperty("httpStatus").GetInt32());
        Assert.Equal(status switch
        {
            HttpStatusCode.TooManyRequests => "Quota",
            HttpStatusCode.Unauthorized => "Key",
            _ => "Unavailable"
        }, failed.GetProperty("code").GetString());
        using var response = await client.PostAsJsonAsync("/assistant/talk", new { action = "vaccines", petId = f.PetId });
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("trace").GetProperty("success").GetBoolean());
    }

    [Theory]
    [InlineData("Timeout")]
    [InlineData("Network")]
    [InlineData("Response")]
    public async Task LocalFailuresAreClassifiedWithoutLeakingExceptions(string code)
    {
        handler.Respond = () => code switch
        {
            "Timeout" => throw new TaskCanceledException(handler.Key),
            "Network" => throw new HttpRequestException(handler.Key),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { candidates = Array.Empty<object>() }) }
        };
        var result = await Ask("Aşı takvimimi göster");
        Assert.Equal(code, result.GetProperty("code").GetString());
        Assert.False(result.TryGetProperty("trace", out _));
        Assert.True(result.GetProperty("demo").GetBoolean());
    }

    [Theory]
    [InlineData(400, "INVALID_ARGUMENT", "API_KEY_INVALID", "Key")]
    [InlineData(400, "INVALID_ARGUMENT", "INVALID_SCHEMA", "Request")]
    [InlineData(403, "PERMISSION_DENIED", "SERVICE_DISABLED", "Permission")]
    [InlineData(404, "NOT_FOUND", "", "Model")]
    [InlineData(429, "RESOURCE_EXHAUSTED", "", "Quota")]
    public async Task ProviderDetailsStayPrivate(int http, string status, string reason, string code)
    {
        handler.Respond = () => new HttpResponseMessage((HttpStatusCode)http)
        {
            Content = JsonContent.Create(new { error = new { status, message = handler.Key,
                details = new[] { new { reason, metadata = handler.Key } } } })
        };
        var result = await Ask("Pati'nin aşı takvimini göster");
        Assert.Equal(code, result.GetProperty("code").GetString());
        Assert.Equal(status, result.GetProperty("googleStatus").GetString());
        Assert.Equal(http, result.GetProperty("httpStatus").GetInt32());
        Assert.False(result.TryGetProperty("trace", out _));
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await f.DisposeAsync();
    }
}
