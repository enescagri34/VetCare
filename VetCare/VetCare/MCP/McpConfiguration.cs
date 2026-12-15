using System.Net;
using Microsoft.AspNetCore.Http.Features;
using ModelContextProtocol.AspNetCore;
using VetCare.Mcp.Tools;

namespace VetCare.Mcp;

public static class McpConfiguration
{
    public static void AddVetCareMcp(this WebApplicationBuilder builder)
    {
        // Araç girdileri, sonuçları ve çağrı hataları SDK günlüklerine taşınmasın.
        builder.Logging.AddFilter("ModelContextProtocol", LogLevel.None);
        builder.Services.AddMcpServer()
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<ClinicTools>()
            .AddAuthorizationFilters();
    }

    public static void UseLocalMcp(this WebApplication app, bool enabled)
    {
        app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/mcp"), branch =>
        {
            branch.UseExceptionHandler(errors => errors.Run(ctx =>
                Results.Problem(statusCode: 500, title: "İşlem tamamlanamadı.").ExecuteAsync(ctx)));
            branch.Use(async (ctx, next) =>
            {
                ctx.Response.OnStarting(() =>
                {
                    ctx.Response.Headers.CacheControl = "no-store";
                    return Task.CompletedTask;
                });
                var request = ctx.Request;
                if (!enabled)
                {
                    ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
                var remote = ctx.Connection.RemoteIpAddress;
                var local = remote == null ? app.Environment.IsEnvironment("Testing") :
                    IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote);
                if (!request.IsHttps || !local ||
                    !string.Equals(request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                    (ctx.Connection.LocalPort != 0 && (request.Host.Port ?? 443) != ctx.Connection.LocalPort) ||
                    (request.Headers.ContainsKey("Origin") && !string.Equals(request.Headers.Origin.ToString(),
                        $"https://{request.Host}", StringComparison.OrdinalIgnoreCase)))
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }

                const int maxBytes = 64 * 1024;
                if (request.ContentLength > maxBytes)
                {
                    ctx.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                    return;
                }
                if (ctx.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                    limit.MaxRequestBodySize = Math.Min(limit.MaxRequestBodySize ?? maxBytes, maxBytes);

                await next();
            });
        });
    }
}
