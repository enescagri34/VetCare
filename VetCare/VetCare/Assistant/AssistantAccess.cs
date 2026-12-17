using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VetCare.Models;

namespace VetCare.Assistant;

public static class AssistantAccess
{
    public static void AddVetCareAssistant(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddSingleton<IGeminiKey, GeminiSecrets>();
        services.AddScoped<ChatModel>();
        services.AddHttpClient("ClinicLoopback", http =>
        {
            http.BaseAddress = new Uri("https://localhost:7071/");
            http.Timeout = TimeSpan.FromSeconds(12);
        }).ConfigurePrimaryHttpMessageHandler(LocalHandler).RemoveAllLoggers();
        services.AddHttpClient("Gemini", http =>
        {
            http.Timeout = TimeSpan.FromSeconds(15);
            http.MaxResponseContentBufferSize = 128 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(LocalHandler).RemoveAllLoggers();
    }

    private static HttpMessageHandler LocalHandler() => new HttpClientHandler
    {
        UseCookies = false, UseProxy = false, AllowAutoRedirect = false
    };

    public static bool IsLocal(HttpContext ctx, IWebHostEnvironment env)
    {
        if (!ctx.Request.IsHttps || !string.Equals(ctx.Request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase)) return false;
        if (env.IsEnvironment("Testing")) return ctx.Connection.RemoteIpAddress == null;
        var ip = ctx.Connection.RemoteIpAddress;
        return env.IsDevelopment() && ctx.Request.Host.Port == 7071 && ctx.Connection.LocalPort == 7071
            && ip != null && IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip);
    }

    public static bool Member(ClaimsPrincipal user) => user.IsInRole(RoleNames.Member)
        && !user.IsInRole(RoleNames.Admin) && !user.IsInRole(RoleNames.Veterinarian);

    // Aynı üyenin farklı tarayıcı oturumları bile ayrı bilet ve onay kullanır.
    public static string SessionKey(HttpContext ctx)
    {
        var options = ctx.RequestServices.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        var cookie = options.CookieManager.GetRequestCookie(ctx, options.Cookie.Name!);
        if (string.IsNullOrEmpty(cookie)) throw new UnauthorizedAccessException();
        return "assistant:" + ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) + ":" +
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cookie)));
    }
}

internal sealed class ChatSession(string bearer, DateTimeOffset expires)
{
    public string Bearer { get; } = bearer;
    public DateTimeOffset Expires { get; } = expires;
    public SemaphoreSlim Gate { get; } = new(1, 1);
    public OfferedSlots? Offer { get; set; }
    public BookingApproval? Approval { get; set; }
}

internal record OfferedSlots(int PetId, int ServiceId, int VeterinarianId, decimal Price,
    int Minutes, DateTime[] Starts, DateTimeOffset Until);
internal record BookingApproval(string Id, BookingSummary Summary, DateTimeOffset Until);
internal record BookingSummary(int PetId, string Pet, int ServiceId, string Service,
    int VeterinarianId, string Vet, DateTime StartTime, int DurationMinutes, decimal Price);

public sealed record ChatInput(string Action, int? PetId = null, int? ServiceId = null,
    int? VeterinarianId = null, string? Date = null, string? StartTime = null,
    string? Confirmation = null, string? Message = null);
