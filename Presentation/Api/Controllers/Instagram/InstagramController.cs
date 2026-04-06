using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Application.Services;
using Persistance.Concretes.Services.Instagram;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Api.Controllers;

/// <summary>
/// Instagram Graph API endpoint'leri - OAuth, Webhook doğrulama ve mesaj işlemleri.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class InstagramController : ControllerBase
{
    private readonly InstagramService _instagramService;
    private readonly ILogService _logService;

    public InstagramController(InstagramService instagramService, ILogService logService)
    {
        _instagramService = instagramService;
        _logService = logService;
    }

    /// <summary>
    /// OAuth authorization code'u access token ile değiştirir.
    /// </summary>
    [HttpPost("exchange-code")]
    public async Task<ActionResult<ApiResponse<JsonElement>>> ExchangeCodeAsync(
        [FromBody] ExchangeCodeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _instagramService.ExchangeCodeAsync(request.Code, cancellationToken);
        return Ok(ApiResponse<JsonElement>.Success(result));
    }

    /// <summary>
    /// Instagram hesabını bağlar. OAuth code ile AccessToken alır,
    /// UserSocialMediaAccount ve AccessToken property'si oluşturur.
    /// </summary>
    [HttpPost("connect-instagram")]
    public async Task<ActionResult<ApiResponse<ConnectInstagramResponse>>> ConnectInstagramAsync(
        [FromBody] ConnectInstagramRequest request,
        CancellationToken cancellationToken)
    {
        var userAccount = await _instagramService.ConnectInstagramAsync(
            request.CompanyId,
            request.UserId,
            request.Code,
            cancellationToken);

        var response = new ConnectInstagramResponse(
            userAccount.Id,
            userAccount.CompanyId,
            userAccount.UserId,
            userAccount.SocialMediaAccountId,
            userAccount.CreatedDate);

        return Ok(ApiResponse<ConnectInstagramResponse>.Created(response));
    }

    /// <summary>
    /// Meta/Instagram webhook doğrulama (GET).
    /// Meta bu endpoint'e subscribe sırasında GET isteği atar.
    /// </summary>
    [HttpGet("webhook")]
    [AllowAnonymous]
    public IActionResult VerifyWebhook(
        [FromQuery(Name = "hub.mode")] string mode,
        [FromQuery(Name = "hub.verify_token")] string verifyToken,
        [FromQuery(Name = "hub.challenge")] string challenge)
    {
        if (mode == "subscribe" && InstagramService.VerifyWebhookToken(verifyToken))
        {
            return Ok(challenge);
        }

        return Forbid();
    }

    /// <summary>
    /// Meta/Instagram webhook (POST) - Gelen mesajları işler.
    /// </summary>
    [HttpPost("webhook")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<object>>> ReceiveWebhookAsync([FromBody] JsonElement payload)
    {
        var rawJson = payload.GetRawText();

        await _logService.LogInfoAsync(
            rawJson,
            "InstagramWebhook",
            "api/instagram/webhook",
            "POST");

        return Ok(ApiResponse<object>.Success(new { Status = "received" }));
    }
}

// ══════════════════════════════════════════════════════════════════════════════
// REQUEST / RESPONSE DTOs
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// OAuth code exchange isteği.
/// </summary>
public record ExchangeCodeRequest(string Code);

/// <summary>
/// Instagram bağlantı isteği.
/// </summary>
public record ConnectInstagramRequest(Guid CompanyId, Guid UserId, string Code);

/// <summary>
/// Instagram bağlantı yanıtı.
/// </summary>
public record ConnectInstagramResponse(
    Guid UserSocialMediaAccountId,
    Guid CompanyId,
    Guid UserId,
    Guid SocialMediaAccountId,
    DateTime CreatedDate);

// ══════════════════════════════════════════════════════════════════════════════
// INSTAGRAM WEBHOOK PAYLOAD DTOs
// ══════════════════════════════════════════════════════════════════════════════

public class InstagramWebhookPayload
{
    [JsonPropertyName("object")]
    public string? Object { get; set; }

    [JsonPropertyName("entry")]
    public List<InstagramWebhookEntry>? Entry { get; set; }
}

public class InstagramWebhookEntry
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("time")]
    public long Time { get; set; }

    [JsonPropertyName("messaging")]
    public List<InstagramWebhookMessaging>? Messaging { get; set; }
}

public class InstagramWebhookMessaging
{
    [JsonPropertyName("sender")]
    public InstagramWebhookParticipant? Sender { get; set; }

    [JsonPropertyName("recipient")]
    public InstagramWebhookParticipant? Recipient { get; set; }

    [JsonPropertyName("timestamp")]
    public long Timestamp { get; set; }

    [JsonPropertyName("message")]
    public InstagramWebhookMessage? Message { get; set; }
}

public class InstagramWebhookParticipant
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
}

public class InstagramWebhookMessage
{
    [JsonPropertyName("mid")]
    public string? Mid { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }
}
