using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using VetCare.DTOs;
using VetCare.Data;
using VetCare.Models;
using VetCare.Services;

namespace VetCare.Controllers.Api;

[ApiController, Route("api/auth")]
public class AuthApiController(SignInManager<ApplicationUser> signIn, ApiAccess access,
    IOptionsMonitor<BearerTokenOptions> options, IWebHostEnvironment environment) : ControllerBase
{
    [AllowAnonymous, HttpPost("token")]
    [ProducesResponseType<AccessTokenDto>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    public async Task<ActionResult<AccessTokenDto>> Token(LoginRequestDto input, CancellationToken ct)
    {
        var user = await signIn.UserManager.FindByEmailAsync(input.Email.Trim());
        if (user == null ||
            !await AccountConfirmation.AllowsPasswordAsync(signIn, environment, input.Email, input.Password.Length) ||
            !(await signIn.CheckPasswordSignInAsync(user, input.Password, lockoutOnFailure: true)).Succeeded ||
            await signIn.UserManager.GetTwoFactorEnabledAsync(user))
            return Problem(statusCode: 401, title: "Kimlik doğrulanamadı.");

        var principal = await signIn.CreateUserPrincipalAsync(user);
        if (!await access.IsActiveAsync(principal, ct))
            return Problem(statusCode: 403, title: "Hesabın API erişimi yok.");

        // Yerleşik BearerToken doğrulayıcısı için yalnızca erişim bileti üret.
        var scheme = IdentityConstants.BearerScheme;
        var settings = options.Get(scheme);
        var properties = new AuthenticationProperties
        {
            ExpiresUtc = settings.TimeProvider!.GetUtcNow().Add(settings.BearerTokenExpiration)
        };
        var token = settings.BearerTokenProtector.Protect(new AuthenticationTicket(principal, properties, scheme));
        return new AccessTokenDto("Bearer", token, (int)settings.BearerTokenExpiration.TotalSeconds);
    }
}
