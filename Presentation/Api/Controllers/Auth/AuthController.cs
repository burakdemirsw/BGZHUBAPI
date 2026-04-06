using Api.Common.Models;
using Application.DTOs.RegisterInvitation;
using Application.Services;
using Microsoft.AspNetCore.Mvc;
using Api.Controllers.Webhook.DTOs.Auth;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Kullanıcı girişi yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> LoginAsync([FromBody] LoginRequest request)
    {
        var (token, user, subscription) = await _authService.LoginAsync(request.Email, request.Password);

        var data = new AuthResponse(
            user.Id,
            user.CompanyId,
            token.AccessToken,
            token.RefreshToken,
            token.Expiration,
            user.Name,
            user.LastName,
            user.LastLoginDate,
            MapToActivePlanInfo(subscription));

        return Ok(ApiResponse<AuthResponse>.Success(data));
    }

    /// <summary>
    /// Yeni kullanıcı kaydı yapar, AccessToken ve RefreshToken döner.
    /// </summary>
    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RegisterAsync([FromBody] RegisterRequest request)
    {
        var user = new Domain.Entities.User
        {
            Name = request.Name,
            LastName = request.LastName,
            Email = request.Email
        };

        var (token, registeredUser) = await _authService.RegisterAsync(user, request.Password);

        var data = new AuthResponse(
            user.Id,
            registeredUser.CompanyId,
            token.AccessToken,
            token.RefreshToken,
            token.Expiration,
            registeredUser.Name,
            registeredUser.LastName,
            registeredUser.LastLoginDate);

        return Ok(ApiResponse<AuthResponse>.Created(data));
    }

    /// <summary>
    /// Yeni kullanıcı kaydı yapar (şirket ID ile), AccessToken ve RefreshToken döner.
    /// </summary>
    [HttpPost("register-with-company")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RegisterWithCompanyAsync([FromBody] RegisterRequest request)
    {
        var user = new Domain.Entities.User
        {
            Name = request.Name,
            LastName = request.LastName,
            Email = request.Email
        };

        var (token, registeredUser) = await _authService.RegisterWithCompanyAsync(user, request.Password, request.CompanyId);

        var data = new AuthResponse(
            registeredUser.Id,
            registeredUser.CompanyId,
            token.AccessToken,
            token.RefreshToken,
            token.Expiration,
            registeredUser.Name,
            registeredUser.LastName,
            registeredUser.LastLoginDate);

        return Ok(ApiResponse<AuthResponse>.Created(data));
    }

    /// <summary>
    /// RefreshToken ile yeni AccessToken ve RefreshToken alır.
    /// </summary>
    [HttpPost("refresh-token")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RefreshTokenAsync([FromBody] RefreshTokenRequest request)
    {
        var (token, user, subscription) = await _authService.RefreshTokenLoginAsync(request.RefreshToken);

        var data = new AuthResponse(
            user.Id,
            user.CompanyId,
            token.AccessToken,
            token.RefreshToken,
            token.Expiration,
            user.Name,
            user.LastName,
            user.LastLoginDate,
            MapToActivePlanInfo(subscription));

        return Ok(ApiResponse<AuthResponse>.Success(data));
    }

    /// <summary>
    /// Kayıt daveti oluşturur ve davet e-postası gönderir.
    /// </summary>
    [HttpPost("send-register-invitation")]
    public async Task<ActionResult<ApiResponse<RegisterInvitationResponse>>> SendRegisterMailToUserAsync(
        [FromBody] SendRegisterInvitationRequest request)
    {
        // TODO: Gerçek kullanıcı id'si auth context'ten alınmalı
        var invitedByUserId = Guid.Empty;

        var result = await _authService.SendRegisterMailToUserAsync(request, invitedByUserId);
        return Ok(ApiResponse<RegisterInvitationResponse>.Created(result));
    }

    /// <summary>
    /// Davet tokeni ile şirket altında yeni kullanıcı kaydı yapar.
    /// </summary>
    [HttpPost("register-with-invitation")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RegisterWithInvitationAsync(
        [FromBody] RegisterWithInvitationRequest request)
    {
        var (token, user) = await _authService.RegisterWithInvitationAsync(request);

        var data = new AuthResponse(
            user.Id,
            user.CompanyId,
            token.AccessToken,
            token.RefreshToken,
            token.Expiration,
            user.Name,
            user.LastName,
            user.LastLoginDate);

        return Ok(ApiResponse<AuthResponse>.Created(data));
    }

    /// <summary>
    /// Önceden tanımlı bilgilerle test hesabı oluşturur, AccessToken, RefreshToken, e-posta ve şifre döner.
    /// </summary>
    [HttpPost("create-test-account")]
    public async Task<ActionResult<ApiResponse<TestAccountResponse>>> CreateTestAccountAsync()
    {
        var (token, user, email, password) = await _authService.CreateTestAccountAsync();

        var data = new TestAccountResponse(
            user.Id,
            user.CompanyId,
            email,
            password,
            token.AccessToken,
            token.RefreshToken,
            token.Expiration,
            user.Name,
            user.LastName,
            user.LastLoginDate);

        return Ok(ApiResponse<TestAccountResponse>.Created(data));
    }

    /// <summary>
    /// Belirtilen şirket ve kullanıcı için test müşterisi oluşturur.
    /// </summary>
    [HttpPost("create-test-customer")]
    public async Task<ActionResult<ApiResponse<CreateTestCustomerResponse>>> CreateTestCustomerAsync(
        [FromBody] CreateTestCustomerRequest request)
    {
        var (customer, description) = await _authService.CreateTestCustomerForCompanyAsync(
            request.CompanyId, request.UserId);

        var data = new CreateTestCustomerResponse(
            customer.Id,
            customer.CompanyId,
            customer.UserId,
            customer.SocialMediaAccountId,
            customer.PlatformAccountId,
            customer.PlatformUsername,
            customer.PlatformName,
            description.FirstName,
            description.LastName,
            description.Description,
            customer.CreatedDate);

        return Ok(ApiResponse<CreateTestCustomerResponse>.Created(data));
    }

    /// <summary>
    /// Subscription entity'sinden ActivePlanInfo DTO'suna dönüşüm yapar.
    /// </summary>
    private static ActivePlanInfo? MapToActivePlanInfo(Domain.Entities.Subscription? subscription)
    {
        if (subscription?.Plan is null)
            return null;

        var plan = subscription.Plan;
        return new ActivePlanInfo(
            plan.Id,
            plan.Name,
            plan.Description,
            plan.PriceMonthly,
            plan.PriceYearly,
            plan.MaxMessageCount,
            plan.MaxConnectedWebsites,
            plan.MaxUserCount,
            plan.MaxConnectedSocialMediaAccountCount,
            subscription.StartDate,
            subscription.EndDate,
            subscription.TotalMessageLimit,
            subscription.UsedMessageCount,
            subscription.RemainMessageCount);
    }
}
