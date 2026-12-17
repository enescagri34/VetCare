using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using ModelContextProtocol.Client;
using VetCare.DTOs;

namespace VetCare.Assistant;

internal record Choice(int Id, string Name);
internal record ToolTrace(string Tool, object Parameters, JsonElement? Result, bool Success, long ElapsedMs);
internal record SlotResult(decimal? Price, int? DurationMinutes, AvailableSlotDto[] AvailableSlots);

internal sealed class ClinicClient : IDisposable
{
    public const string Vaccines = "get_pet_vaccination_schedule";
    public const string Slots = "get_available_appointment_slots";
    public const string Create = "create_appointment";
    public static readonly string[] Allowed = [Vaccines, Slots, Create];
    private readonly HttpClient http;
    private static readonly Uri Endpoint = new("https://localhost:7071/mcp");

    public ClinicClient(IHttpClientFactory factory, ChatSession session)
    {
        http = factory.CreateClient("ClinicLoopback");
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Bearer);
    }

    // Sadece seçim listeleri REST'ten gelir. Takvim ve yazma her zaman MCP'ye gider.
    public async Task<List<T>> ListAsync<T>(string path, CancellationToken ct)
    {
        var items = new List<T>();
        for (var page = 1; ; page++)
        {
            var separator = path.Contains('?') ? '&' : '?';
            var data = await http.GetFromJsonAsync<PageDto<T>>(
                $"api/{path}{separator}pageSize=100&page={page}", ct) ?? throw new InvalidDataException();
            items.AddRange(data.Items);
            if (page >= data.TotalPages) return items;
        }
    }

    private async Task<McpClient> ConnectAsync(CancellationToken ct)
    {
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = Endpoint, TransportMode = HttpTransportMode.StreamableHttp,
            EnableStandaloneGetStream = false, MaxReconnectionAttempts = 0
        }, http);
        return await McpClient.CreateAsync(transport,
            new McpClientOptions { ProtocolVersion = "2026-07-28" }, cancellationToken: ct);
    }

    public async Task<string[]> DiscoverAsync(CancellationToken ct)
    {
        await using var client = await ConnectAsync(ct);
        var tools = await client.ListToolsAsync(cancellationToken: ct);
        var names = tools.Select(t => t.Name).Intersect(Allowed).ToArray();
        if (names.Length != Allowed.Length) throw new InvalidDataException();
        return names;
    }

    public async Task<ToolTrace> CallAsync(string tool, Dictionary<string, object?> args, CancellationToken ct)
    {
        if (!Allowed.Contains(tool)) throw new InvalidOperationException();
        await using var client = await ConnectAsync(ct);
        var tools = await client.ListToolsAsync(cancellationToken: ct);
        if (!tools.Any(t => t.Name == tool)) throw new InvalidDataException();
        var watch = Stopwatch.StartNew();
        try
        {
            var reply = await client.CallToolAsync(tool, args, cancellationToken: ct);
            watch.Stop();
            if (reply.StructuredContent is not { } body)
                return new(tool, args, null, false, watch.ElapsedMilliseconds);
            var success = reply.IsError != true && (tool != Create ||
                body.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.True);
            return new(tool, args, body, success, watch.ElapsedMilliseconds);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Zaman aşımında yazmanın sonucu belirsizdir. İkinci istek gönderilmez.
            return new(tool, args, null, false, watch.ElapsedMilliseconds);
        }
    }

    public void Dispose() => http.Dispose();
}
