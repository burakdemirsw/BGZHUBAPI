using Application.DTOs.Notification;
using Application.DTOs.NotificationUser;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    // ══════════════════════════════════════════════════════════════════════
    // Notification CRUD
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Bildirimleri sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<NotificationResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _notificationService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<NotificationResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre bildirim getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<NotificationResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _notificationService.GetByIdAsync(id);
        return Ok(ApiResponse<NotificationResponse>.Success(data));
    }

    /// <summary>
    /// Yeni bildirim oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<NotificationResponse>>> CreateAsync([FromBody] CreateNotificationRequest request, CancellationToken cancellationToken)
    {
        var data = await _notificationService.CreateAsync(request);
        var response = ApiResponse<NotificationResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut bildirimi günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateNotificationRequest request, CancellationToken cancellationToken)
    {
        await _notificationService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Bildirim başarıyla güncellendi."));
    }

    /// <summary>
    /// Bildirimi siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _notificationService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Bildirim başarıyla silindi."));
    }

    // ══════════════════════════════════════════════════════════════════════
    // NotificationUser İşlemleri
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Kullanıcıya ait tüm bildirimleri getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<NotificationUserResponse>>>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var data = await _notificationService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<NotificationUserResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait okunmamış bildirimleri getirir.
    /// </summary>
    [HttpGet("unread/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<NotificationUserResponse>>>> GetUnreadByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var data = await _notificationService.GetUnreadByUserIdAsync(userId);
        return Ok(ApiResponse<List<NotificationUserResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait okunmamış bildirim sayısını getirir.
    /// </summary>
    [HttpGet("unread-count/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<int>>> GetUnreadCountByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var count = await _notificationService.GetUnreadCountByUserIdAsync(userId);
        return Ok(ApiResponse<int>.Success(count));
    }

    /// <summary>
    /// Bildirimi birden fazla kullanıcıya gönderir.
    /// </summary>
    [HttpPost("send-to-users")]
    public async Task<ActionResult<ApiResponse<object>>> SendNotificationToUsersAsync([FromBody] SendNotificationRequest request, CancellationToken cancellationToken)
    {
        await _notificationService.SendNotificationToUsersAsync(request);
        return Ok(ApiResponse<object>.NoContent("Bildirim kullanıcılara gönderildi."));
    }

    /// <summary>
    /// Bildirimi okundu olarak işaretler.
    /// </summary>
    [HttpPost("mark-as-read/{notificationUserId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> MarkAsReadAsync(Guid notificationUserId, CancellationToken cancellationToken)
    {
        await _notificationService.MarkAsReadAsync(notificationUserId);
        return Ok(ApiResponse<object>.NoContent("Bildirim okundu olarak işaretlendi."));
    }

    /// <summary>
    /// Kullanıcının tüm bildirimlerini okundu olarak işaretler.
    /// </summary>
    [HttpPost("mark-all-as-read/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> MarkAllAsReadByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        await _notificationService.MarkAllAsReadByUserIdAsync(userId);
        return Ok(ApiResponse<object>.NoContent("Tüm bildirimler okundu olarak işaretlendi."));
    }
}
