using System.Security.Claims;
using Api.Common.Models;
using Application.DTOs.PushNotification;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Telefon / tarayıcı bildirimleri (Web Push), cihaz tarafı: kullanıcı kendi cihazında bildirimleri açar, kapatır ve
/// dener. Kullanıcı istekten alınmaz, token'dakidir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class PushNotificationsController : ControllerBase
{
    private readonly IPushNotificationService _pushNotificationService;

    public PushNotificationsController(IPushNotificationService pushNotificationService)
    {
        _pushNotificationService = pushNotificationService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Tarayıcının bildirim aboneliği için sunucunun açık anahtarı.</summary>
    [HttpPost("public-key")]
    public async Task<ActionResult<ApiResponse<PushPublicKeyResponse>>> GetPublicKeyAsync()
    {
        var data = await _pushNotificationService.GetPublicKeyAsync();
        return Ok(ApiResponse<PushPublicKeyResponse>.Success(data));
    }

    /// <summary>Bu cihazı kullanıcıya bağlar; bildirimler bu cihaza gelir.</summary>
    [HttpPost("subscribe")]
    public async Task<ActionResult<ApiResponse<object>>> SubscribeAsync([FromBody] SavePushSubscriptionRequest request)
    {
        await _pushNotificationService.SaveAsync(CurrentUserId, request);
        return Ok(ApiResponse<object>.NoContent("Bildirimler bu cihazda açıldı."));
    }

    /// <summary>Bu cihazda bildirimleri kapatır.</summary>
    [HttpPost("unsubscribe")]
    public async Task<ActionResult<ApiResponse<object>>> UnsubscribeAsync([FromBody] PushDeviceRequest request)
    {
        await _pushNotificationService.RemoveAsync(CurrentUserId, request.Endpoint);
        return Ok(ApiResponse<object>.NoContent("Bildirimler bu cihazda kapatıldı."));
    }

    /// <summary>Bu cihaza deneme bildirimi gönderir.</summary>
    [HttpPost("test")]
    public async Task<ActionResult<ApiResponse<PushTestResponse>>> SendTestAsync([FromBody] PushDeviceRequest request)
    {
        var data = await _pushNotificationService.SendTestAsync(CurrentUserId, request.Endpoint);
        return Ok(ApiResponse<PushTestResponse>.Success(data));
    }
}
