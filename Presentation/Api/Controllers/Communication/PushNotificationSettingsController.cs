using Api.Common;
using Ai.Application.Services;
using System.Security.Claims;
using Api.Common.Models;
using Application.DTOs.PushNotification;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Bildirim Ayarları: şirketin hangi bildirimleri alacağı (uygulama ve tip bazında bildirim ve mail aç / kapat, tipin ayarı). Şirket
/// verilmezse token'daki kullanıcının şirketidir; başka şirketin ayarını yalnız Sistem Yöneticisi görür ve değiştirir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[AiActionApp("Bildirimler")]
[Route("api/[controller]")]
public class PushNotificationSettingsController : ControllerBase
{
    private readonly IPushNotificationSettingService _settingService;

    public PushNotificationSettingsController(IPushNotificationSettingService settingService)
    {
        _settingService = settingService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Şirketin bildirim tipleri ve ayarları, uygulamalara göre gruplu (uygulama verilirse yalnız o uygulama).</summary>
    [AiAction("notifications.get_settings", AiAppActionKind.Read, "Bildirimlerin ayarları: hangi uygulamada hangi bildirim açık, hangisi mail ya da SMS olarak da gidiyor, SMS'leri hangi SMS terminali gönderiyor (isteğe bağlı tek uygulama).", MenuUrl = MenuUrls.NotificationSettings)]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<PushNotificationSettingsResponse>>> GetAsync([FromBody] PushNotificationSettingsRequest request, CancellationToken cancellationToken)
    {
        var data = await _settingService.GetAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<PushNotificationSettingsResponse>.Success(data));
    }

    /// <summary>Verilen tiplerin ayarını kaydeder; dönen yanıt şirketin bütün ayarlarıdır.</summary>
    [AiAction("notifications.save_settings", AiAppActionKind.Change, "Verilen bildirim tiplerini, maillerini ve SMS'lerini açar ya da kapatır, uygulamanın SMS terminalini seçer; şirketin bütün kullanıcılarına uygulanır. Yalnız mail ya da SMS değişecekse isEnabled'ın bugünkü değeri gönderilir; SMS açılacaksa uygulamanın SMS terminali seçili olmalıdır.", MenuUrl = MenuUrls.NotificationSettings, CurrentValueAction = "notifications.get_settings")]
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<PushNotificationSettingsResponse>>> SaveAsync([FromBody] SavePushNotificationSettingsRequest request, CancellationToken cancellationToken)
    {
        var data = await _settingService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<PushNotificationSettingsResponse>.Success(data));
    }
}
