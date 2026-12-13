using System.Security.Claims;
using Api.Common.Models;
using Api.OpenApi;
using Application.DTOs.Auth;
using Application.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

/// <summary>
/// API belgesinin (Scalar) giriş uçları; sayfası <c>wwwroot/api-docs/login.html</c>. Yalnız Sistem Yöneticisi girer ve şirket
/// ayarı kapalı olsa da e-posta kodu her zaman istenir. Token dönmez, yalnız belgeyi açan çerezi yazar
/// (<see cref="ApiDocsAccess"/>).
/// </summary>
[AllowAnonymous]
[EnableRateLimiting(ApiDocsAccess.RateLimitPolicyName)]
[ApiExplorerSettings(IgnoreApi = true)]
[ApiController]
[Route("api-docs")]
public class ApiDocsLoginController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ITwoFactorLoginService _twoFactorLogin;

    public ApiDocsLoginController(IAuthService authService, ITwoFactorLoginService twoFactorLogin)
    {
        _authService = authService;
        _twoFactorLogin = twoFactorLogin;
    }

    /// <summary>E-posta / şifreyi ve Sistem Yöneticisi rolünü doğrular, e-postaya kod gönderir.</summary>
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<TwoFactorChallengeResponse>>> LoginAsync([FromBody] ApiDocsLoginRequest request)
    {
        var challenge = await _authService.StartSystemAdminLoginAsync(request.Email, request.Password);
        return Ok(ApiResponse<TwoFactorChallengeResponse>.Success(challenge));
    }

    /// <summary>Kodu doğrular ve belge oturumunu açar.</summary>
    [HttpPost("verify")]
    public async Task<ActionResult<ApiResponse<object>>> VerifyAsync([FromBody] VerifyTwoFactorRequest request)
    {
        var user = await _authService.CompleteSystemAdminLoginAsync(request.ChallengeId, request.Code);

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], ApiDocsAccess.Scheme);
        await HttpContext.SignInAsync(ApiDocsAccess.Scheme, new ClaimsPrincipal(identity));
        return Ok(ApiResponse<object>.NoContent("Giriş yapıldı."));
    }

    /// <summary>Yeni kod gönderir; önceki kod geçersiz olur.</summary>
    [HttpPost("resend")]
    public async Task<ActionResult<ApiResponse<TwoFactorChallengeResponse>>> ResendAsync([FromBody] ResendTwoFactorRequest request)
    {
        var challenge = await _twoFactorLogin.ResendAsync(request.ChallengeId);
        return Ok(ApiResponse<TwoFactorChallengeResponse>.Success(challenge));
    }
}

public record ApiDocsLoginRequest(string Email, string Password);
