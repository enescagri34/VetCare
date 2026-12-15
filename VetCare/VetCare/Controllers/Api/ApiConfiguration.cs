using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using VetCare.Services;

namespace VetCare.Controllers.Api;

public static class ApiConfiguration
{
    public static void AddVetCareApi(this IServiceCollection services)
    {
        services.AddScoped<ApiAccess>();
        services.AddAuthentication().AddBearerToken(IdentityConstants.BearerScheme,
            options => options.BearerTokenExpiration = TimeSpan.FromMinutes(30));
        services.AddAuthorizationBuilder().AddPolicy(ApiAccess.Policy, policy =>
        {
            policy.AddAuthenticationSchemes(IdentityConstants.BearerScheme);
            policy.RequireAuthenticatedUser();
            policy.RequireAssertion(context => context.Resource is HttpContext http
                ? http.RequestServices.GetRequiredService<ApiAccess>()
                    .ValidateAsync(context.User, http.RequestAborted)
                : Task.FromResult(false));
        });

        services.AddOpenApi(options =>
        {
            options.ShouldInclude = description =>
                description.RelativePath?.StartsWith("api/", StringComparison.OrdinalIgnoreCase) == true;
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "VetCare REST API";
                document.Components ??= new();
                document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
                {
                    ["Bearer"] = new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.Http, Scheme = "bearer",
                        BearerFormat = "ASP.NET Core Identity opaque token"
                    }
                };
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                var metadata = context.Description.ActionDescriptor.EndpointMetadata;
                if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
                {
                    operation.Security = [new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
                    }];
                    var roles = metadata.OfType<IAuthorizeData>().Select(a => a.Roles)
                        .FirstOrDefault(r => !string.IsNullOrEmpty(r));
                    operation.Description = "Yetkili roller · " + (roles ?? "Admin,Member,Veterinarian");
                    operation.Responses?.TryAdd("401", new OpenApiResponse { Description = "Kimlik doğrulanamadı" });
                    operation.Responses?.TryAdd("403", new OpenApiResponse { Description = "Erişim engellendi" });
                }
                operation.Responses?.TryAdd("400", new OpenApiResponse { Description = "Geçersiz istek" });
                operation.Responses?.TryAdd("500", new OpenApiResponse { Description = "Sunucu hatası" });
                return Task.CompletedTask;
            });
        });
    }

    public static void UseVetCareApi(this IApplicationBuilder app)
    {
        app.UseWhen(context => context.Request.Path.StartsWithSegments("/api"), api =>
        {
            api.UseExceptionHandler(errors => errors.Run(context =>
                Results.Problem(statusCode: 500, title: "İşlem tamamlanamadı.").ExecuteAsync(context)));
            api.UseStatusCodePages(status => Results.Problem(statusCode: status.HttpContext.Response.StatusCode)
                .ExecuteAsync(status.HttpContext));
            api.Use(async (context, next) =>
            {
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers.CacheControl = "no-store";
                    return Task.CompletedTask;
                });
                if (!context.Request.IsHttps)
                {
                    await Results.Problem(statusCode: 400, title: "HTTPS kullanınız.").ExecuteAsync(context);
                    return;
                }
                await next();
            });
        });
    }
}
