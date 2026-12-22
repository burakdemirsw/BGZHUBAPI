using Api.Common.Models;
using Application.DTOs.Auth;
using Application.Services;
using Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    /// <summary>Şifre sıfırlama uçlarının IP başına istek sınırı (Program.cs)</summary>
    public const string PasswordResetRateLimitPolicyName = "PasswordReset";

    /// <summary>Giriş: şifre denemesi yapılamasın (IP başına dakikada sınır, Program.cs).</summary>
    public const string LoginRateLimitPolicyName = "auth-login";

    /// <summary>İki adımlı giriş: kod denemesi ve mail yağdırma yapılamasın.</summary>
    public const string TwoFactorRateLimitPolicyName = "auth-two-factor";

    /// <summary>Kayıt: her kayıt şirket ve kullanıcı açar; aynı IP'den toplu kayıt yapılamasın (saatlik sınır).</summary>
    public const string RegisterRateLimitPolicyName = "auth-register";

    /// <summary>Oturum yenileme: açık panel kendisi çağırır, sınır geniştir.</summary>
    public const string RefreshTokenRateLimitPolicyName = "auth-refresh-token";

    private const int MaxEmailLength = 254;

    private readonly IAuthService _authService;
    private readonly ITwoFactorLoginService _twoFactorLogin;
    private readonly IPasswordResetCodeService _passwordResetCodes;

    public AuthController(IAuthService authService, ITwoFactorLoginService twoFactorLogin, IPasswordResetCodeService passwordResetCodes)
    {
        _authService = authService;
        _twoFactorLogin = twoFactorLogin;
        _passwordResetCodes = passwordResetCodes;
    }

    /// <summary>
    /// Kullanıcı girişi yapar, AccessToken ve RefreshToken döner. Şirkette iki adımlı doğrulama açıksa token yerine
    /// <c>twoFactor</c> dolu gelir; giriş <c>two-factor/verify</c> ile tamamlanır.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(LoginRateLimitPolicyName)]
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> LoginAsync([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(ApiResponse<AuthResponse>.Fail("Email ve şifre zorunludur.", 400));

        var result = await _authService.LoginAsync(request.Email, request.Password, request.ApplicationCode);

        var data = result.Session is { } session
            ? MapAuthResponse(session.User, session.Token, session.Token.RefreshToken, session.LoginFlow)
            : AuthResponse.TwoFactorRequired(result.TwoFactor!);
        return Ok(ApiResponse<AuthResponse>.Success(data));
    }

    /// <summary>
    /// İki adımlı girişte e-postaya gelen kodu doğrular, AccessToken ve RefreshToken döner.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(TwoFactorRateLimitPolicyName)]
    [HttpPost("two-factor/verify")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> VerifyTwoFactorAsync([FromBody] VerifyTwoFactorRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            return BadRequest(ApiResponse<AuthResponse>.Fail("Doğrulama kodu zorunludur.", 400));

        var session = await _authService.CompleteTwoFactorLoginAsync(request.ChallengeId, request.Code);

        var data = MapAuthResponse(session.User, session.Token, session.Token.RefreshToken, session.LoginFlow);
        return Ok(ApiResponse<AuthResponse>.Success(data));
    }

    /// <summary>
    /// İki adımlı girişte yeni kod gönderir; önceki kod geçersiz olur, sonraki doğrulama yeni <c>challengeId</c> ile yapılır.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(TwoFactorRateLimitPolicyName)]
    [HttpPost("two-factor/resend")]
    public async Task<ActionResult<ApiResponse<TwoFactorChallengeResponse>>> ResendTwoFactorAsync([FromBody] ResendTwoFactorRequest request)
    {
        var challenge = await _twoFactorLogin.ResendAsync(request.ChallengeId);
        return Ok(ApiResponse<TwoFactorChallengeResponse>.Success(challenge));
    }

    /// <summary>
    /// Şifresini unutan kullanıcının e-postasına kod gönderir. Adres kayıtlı olmasa da yanıt aynıdır.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PasswordResetRateLimitPolicyName)]
    [HttpPost("password-reset/request")]
    public ActionResult<ApiResponse<PasswordResetRequestedResponse>> RequestPasswordReset([FromBody] RequestPasswordResetRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > MaxEmailLength)
            return BadRequest(ApiResponse<PasswordResetRequestedResponse>.Fail("Geçerli bir e-posta adresi yazın.", 400));

        return Ok(ApiResponse<PasswordResetRequestedResponse>.Success(_passwordResetCodes.Request(request.Email)));
    }

    /// <summary>
    /// E-postaya gelen kodla yeni şifreyi kaydeder. Oturum açmaz; kullanıcı yeni şifreyle giriş yapar.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PasswordResetRateLimitPolicyName)]
    [HttpPost("password-reset/confirm")]
    public async Task<ActionResult<ApiResponse<object>>> ConfirmPasswordResetAsync([FromBody] ConfirmPasswordResetRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Code))
            return BadRequest(ApiResponse<object>.Fail("E-posta ve doğrulama kodu zorunludur.", 400));

        await _authService.ResetPasswordWithCodeAsync(request.Email, request.Code, request.NewPassword);
        return Ok(ApiResponse<object>.NoContent("Şifreniz değiştirildi."));
    }

    /// <summary>
    /// Yeni kullanıcı kaydı yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RegisterRateLimitPolicyName)]
    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RegisterAsync([FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(ApiResponse<AuthResponse>.Fail("Email ve şifre zorunludur.", 400));

        var user = new User
        {
            Name = request.Name,
            LastName = request.LastName,
            Email = request.Email.Trim(),
            Gender = request.Gender,
            CompanyId = request.CompanyId
        };

        var (token, registeredUser) = await _authService.RegisterAsync(user, request.Password, request.ApplicationCode);

        var data = MapAuthResponse(registeredUser, token, token.RefreshToken);
        return Ok(ApiResponse<AuthResponse>.Created(data));
    }

    /// <summary>
    /// RefreshToken ile yeni AccessToken ve RefreshToken alır.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RefreshTokenRateLimitPolicyName)]
    [HttpPost("refresh-token")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RefreshTokenAsync([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return BadRequest(ApiResponse<AuthResponse>.Fail("RefreshToken zorunludur.", 400));

        var (token, user, _) = await _authService.RefreshTokenLoginAsync(request.RefreshToken);

        var data = MapAuthResponse(user, token, token.RefreshToken);
        return Ok(ApiResponse<AuthResponse>.Success(data));
    }

    private static AuthResponse MapAuthResponse(User user, Token token, string refreshToken, string? loginFlow = null)
    {
        return new AuthResponse(
            user.Id,
            user.CompanyId,
            token.AccessToken,
            refreshToken,
            token.Expiration,
            user.Name,
            user.LastName,
            user.LastLoginDate,
            LoginFlow: loginFlow);
    }
}

public record LoginRequest(string Email, string Password, string? ApplicationCode = null);

public record RegisterRequest(
    string Name,
    string LastName,
    string Email,
    string Password,
    string? Gender  = "Company",
    Guid? CompanyId = null,
    string? ApplicationCode = null);

public record RefreshTokenRequest(string RefreshToken);

public record VerifyTwoFactorRequest(Guid ChallengeId, string Code);

public record ResendTwoFactorRequest(Guid ChallengeId);

public record RequestPasswordResetRequest(string Email);

public record ConfirmPasswordResetRequest(string Email, string Code, string NewPassword);

public record AuthResponse(
    Guid UserId,
    Guid? CompanyId,
    string AccessToken,
    string RefreshToken,
    DateTime Expiration,
    string Name,
    string LastName,
    DateTime LastLoginDate,
    TwoFactorChallengeResponse? TwoFactor = null,
    string? LoginFlow = null)
{
    // LoginFlow: şirkete özel giriş akışı (Companies.LoginFlowCode); client girişten sonra açılacak sayfayı ondan seçer.
    /// <summary>Oturum açılmadı, e-postadaki kod bekleniyor: yalnız <see cref="TwoFactor"/> doludur, kullanıcı bilgisi dönmez.</summary>
    public static AuthResponse TwoFactorRequired(TwoFactorChallengeResponse challenge) => new(
        Guid.Empty, null, string.Empty, string.Empty, default, string.Empty, string.Empty, default, challenge);
}
