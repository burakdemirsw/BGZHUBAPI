using Api.Common;
using Ai.Application.Services;
using System.Security.Claims;
using Api.Common.Models;
using Application.DTOs.NotificationInbox;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Kullanıcının uygulama içindeki bildirimleri (zil simgesi). Kullanıcı istekten alınmaz, token'dakidir: herkes yalnız
/// kendi bildirimlerini görür ve okundu yapar.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[AiActionApp("Bildirimler")]
[Route("api/[controller]")]
public class NotificationInboxController : ControllerBase
{
    private readonly INotificationInboxService _notificationInboxService;

    public NotificationInboxController(INotificationInboxService notificationInboxService)
    {
        _notificationInboxService = notificationInboxService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>En yeni bildirimler ve okunmamış sayısı.</summary>
    [AiAction("notifications.list", AiAppActionKind.Read, "Kullanıcının son bildirimleri ve okunmamış sayısı.")]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<NotificationInboxResponse>>> GetListAsync(CancellationToken cancellationToken)
    {
        var data = await _notificationInboxService.GetAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<NotificationInboxResponse>.Success(data));
    }

    /// <summary>Bildirimi okundu yapar.</summary>
    [HttpPost("mark-read")]
    public async Task<ActionResult<ApiResponse<object>>> MarkReadAsync([FromBody] MarkNotificationReadRequest request, CancellationToken cancellationToken)
    {
        await _notificationInboxService.MarkReadAsync(CurrentUserId, request.Id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Bildirim okundu olarak işaretlendi."));
    }

    /// <summary>Bütün bildirimleri okundu yapar.</summary>
    [AiAction("notifications.mark_all_read", AiAppActionKind.Change, "Kullanıcının bütün bildirimlerini okundu yapar.")]
    [HttpPost("mark-all-read")]
    public async Task<ActionResult<ApiResponse<object>>> MarkAllReadAsync(CancellationToken cancellationToken)
    {
        await _notificationInboxService.MarkAllReadAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Bütün bildirimler okundu olarak işaretlendi."));
    }
}
