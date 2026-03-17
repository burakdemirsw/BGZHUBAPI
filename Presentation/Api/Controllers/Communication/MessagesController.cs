using Application.DTOs.Message;
using Api.Common.Models;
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
    /// Konuşmaya ait mesajları getirir.
    /// </summary>
    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<IActionResult> GetByConversationIdAsync(Guid conversationId)
    {
        var data = await _messageService.GetByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<MessageResponse>>.Success(data));
    }

    /// <summary>
    /// Konuşmaya ait okunmamış mesajları getirir.
    /// </summary>
    [HttpGet("unread/by-conversation/{conversationId:guid}")]
    public async Task<IActionResult> GetUnreadByConversationIdAsync(Guid conversationId)
    {
        var data = await _messageService.GetUnreadByConversationIdAsync(conversationId);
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
