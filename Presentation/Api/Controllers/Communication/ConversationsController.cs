using Application.DTOs.Customer;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ConversationsController : ControllerBase
{
    private readonly IConversationService _conversationService;

    public ConversationsController(IConversationService conversationService)
    {
        _conversationService = conversationService;
    }

    /// <summary>
    /// Tüm konuşmaları getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _conversationService.GetAllAsync();
        return Ok(ApiResponse<List<ConversationResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre konuşma getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _conversationService.GetByIdAsync(id);
        return Ok(ApiResponse<ConversationResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait konuşmaları getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<IActionResult> GetByUserIdAsync(Guid userId)
    {
        var data = await _conversationService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<ConversationResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait okunmamış konuşmaları getirir.
    /// </summary>
    [HttpGet("unread/by-user/{userId:guid}")]
    public async Task<IActionResult> GetUnreadByUserIdAsync(Guid userId)
    {
        var data = await _conversationService.GetUnreadByUserIdAsync(userId);
        return Ok(ApiResponse<List<ConversationResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni konuşma oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateConversationRequest request)
    {
        var data = await _conversationService.CreateAsync(request);
        var response = ApiResponse<ConversationResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Konuşmayı günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateConversationRequest request)
    {
        await _conversationService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Konuşma başarıyla güncellendi."));
    }

    /// <summary>
    /// Konuşmayı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _conversationService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma başarıyla silindi."));
    }

    /// <summary>
    /// Konuşmayı okundu olarak işaretler.
    /// </summary>
    [HttpPost("{id:guid}/mark-read")]
    public async Task<IActionResult> MarkAsReadAsync(Guid id)
    {
        await _conversationService.MarkAsReadAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma okundu olarak işaretlendi."));
    }
}
