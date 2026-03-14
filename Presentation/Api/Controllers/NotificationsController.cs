using Application.DTOs.Notification;
using Api.Models;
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

    /// <summary>
    /// Tüm bildirimleri getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _notificationService.GetAllAsync();
        return Ok(ApiResponse<List<NotificationResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre bildirim getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _notificationService.GetByIdAsync(id);
        return Ok(ApiResponse<NotificationResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait tüm bildirimleri getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<IActionResult> GetByUserIdAsync(Guid userId)
    {
        var data = await _notificationService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<NotificationResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait okunmamış bildirimleri getirir.
    /// </summary>
    [HttpGet("unread/{userId:guid}")]
    public async Task<IActionResult> GetUnreadByUserIdAsync(Guid userId)
    {
        var data = await _notificationService.GetUnreadByUserIdAsync(userId);
        return Ok(ApiResponse<List<NotificationResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait okunmamış bildirim sayısını getirir.
    /// </summary>
    [HttpGet("unread-count/{userId:guid}")]
    public async Task<IActionResult> GetUnreadCountByUserIdAsync(Guid userId)
    {
        var count = await _notificationService.GetUnreadCountByUserIdAsync(userId);
        return Ok(ApiResponse<int>.Success(count));
    }

    /// <summary>
    /// Yeni bildirim oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateNotificationRequest request)
    {
        var data = await _notificationService.CreateAsync(request);
        var response = ApiResponse<NotificationResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut bildirimi günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateNotificationRequest request)
    {
        await _notificationService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Bildirim başarıyla güncellendi."));
    }

    /// <summary>
    /// Bildirimi okundu olarak işaretler.
    /// </summary>
    [HttpPost("mark-as-read/{id:guid}")]
    public async Task<IActionResult> MarkAsReadAsync(Guid id)
    {
        await _notificationService.MarkAsReadAsync(id);
        return Ok(ApiResponse<object>.NoContent("Bildirim okundu olarak işaretlendi."));
    }

    /// <summary>
    /// Kullanıcının tüm bildirimlerini okundu olarak işaretler.
    /// </summary>
    [HttpPost("mark-all-as-read/{userId:guid}")]
    public async Task<IActionResult> MarkAllAsReadByUserIdAsync(Guid userId)
    {
        await _notificationService.MarkAllAsReadByUserIdAsync(userId);
        return Ok(ApiResponse<object>.NoContent("Tüm bildirimler okundu olarak işaretlendi."));
    }

    /// <summary>
    /// Bildirimi siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _notificationService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Bildirim başarıyla silindi."));
    }
}
