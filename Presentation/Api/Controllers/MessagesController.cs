using Application.DTOs.Message;
using Api.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class MessagesController : ControllerBase
{
    private readonly IMessageService _messageService;

    public MessagesController(IMessageService messageService)
    {
        _messageService = messageService;
    }

    /// <summary>
    /// Tüm mesajları getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _messageService.GetAllAsync();
        return Ok(ApiResponse<List<MessageResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre mesaj getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _messageService.GetByIdAsync(id);
        return Ok(ApiResponse<MessageResponse>.Success(data));
    }

    /// <summary>
    /// Uygulamaya ait mesajları getirir.
    /// </summary>
    [HttpGet("by-application/{IntegrationId:guid}")]
    public async Task<IActionResult> GetByApplicationIdAsync(Guid IntegrationId)
    {
        var data = await _messageService.GetByApplicationIdAsync(IntegrationId);
        return Ok(ApiResponse<List<MessageResponse>>.Success(data));
    }

    /// <summary>
    /// Atanan kullanıcıya ait mesajları getirir.
    /// </summary>
    [HttpGet("by-assigned-user/{assignedUserId:guid}")]
    public async Task<IActionResult> GetByAssignedUserIdAsync(Guid assignedUserId)
    {
        var data = await _messageService.GetByAssignedUserIdAsync(assignedUserId);
        return Ok(ApiResponse<List<MessageResponse>>.Success(data));
    }

    /// <summary>
    /// Gönderene (FromId) göre mesajları getirir.
    /// </summary>
    [HttpGet("by-from/{fromId}")]
    public async Task<IActionResult> GetByFromIdAsync(string fromId)
    {
        var data = await _messageService.GetByFromIdAsync(fromId);
        return Ok(ApiResponse<List<MessageResponse>>.Success(data));
    }

    /// <summary>
    /// Gönderene ait okunmamış mesajları getirir.
    /// </summary>
    [HttpGet("unread/by-from/{fromId}")]
    public async Task<IActionResult> GetUnreadMessagesByFromIdAsync(string fromId)
    {
        var data = await _messageService.GetUnreadMessagesByFromIdAsync(fromId);
        return Ok(ApiResponse<List<MessageResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni mesaj oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateMessageRequest request)
    {
        var data = await _messageService.CreateAsync(request);
        var response = ApiResponse<MessageResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mesajı günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateMessageRequest request)
    {
        await _messageService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Mesaj başarıyla güncellendi."));
    }

    /// <summary>
    /// Mesajı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _messageService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Mesaj başarıyla silindi."));
    }

    /// <summary>
    /// Mesajı okundu olarak işaretler.
    /// </summary>
    [HttpPost("{id:guid}/mark-read")]
    public async Task<IActionResult> MarkAsReadAsync(Guid id)
    {
        await _messageService.MarkAsReadAsync(id);
        return Ok(ApiResponse<object>.NoContent("Mesaj okundu olarak işaretlendi."));
    }
}
