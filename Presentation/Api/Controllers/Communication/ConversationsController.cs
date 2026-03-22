using Application.DTOs.Customer;
using Application.DTOs.Chat;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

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

    // ══════════════════════════════════════════════════════════════════════════════
    // CHAT UI ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Sidebar için conversation tiplerinin sayılarını getirir.
    /// (Gelen Mesajlar, Arşivlenenler, Kilitlenenler)
    /// </summary>
    [HttpGet("sidebar")]
    public async Task<ActionResult<ApiResponse<ConversationSidebarResponse>>> GetSidebarAsync()
    {
        var userId = GetUserIdFromClaims();
        var data = await _conversationService.GetSidebarCountsAsync(userId);
        return Ok(ApiResponse<ConversationSidebarResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcının sohbet listesini getirir.
    /// </summary>
    [HttpGet("list")]
    public async Task<ActionResult<ApiResponse<ConversationListResponse>>> GetConversationListAsync([FromQuery] GetConversationsRequest request)
    {
        var userId = GetUserIdFromClaims();
        var data = await _conversationService.GetUserConversationsAsync(userId, request);
        return Ok(ApiResponse<ConversationListResponse>.Success(data));
    }

    /// <summary>
    /// Conversation'a ait mesajları getirir.
    /// </summary>
    [HttpGet("{conversationId:guid}/messages")]
    public async Task<ActionResult<ApiResponse<ConversationMessagesResponse>>> GetConversationMessagesAsync(Guid conversationId)
    {
        var userId = GetUserIdFromClaims();
        var data = await _conversationService.GetConversationMessagesAsync(userId, conversationId);
        return Ok(ApiResponse<ConversationMessagesResponse>.Success(data));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CRUD ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Konuşmaları sayfalanmış olarak getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<ConversationResponse>>>> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _conversationService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ConversationResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre konuşma getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ConversationResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _conversationService.GetByIdAsync(id);
        return Ok(ApiResponse<ConversationResponse>.Success(data));
    }

    /// <summary>
    /// Sosyal medya hesabına ait konuşmaları getirir.
    /// </summary>
    [HttpGet("by-social-media-account/{socialMediaAccountId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationResponse>>>> GetBySocialMediaAccountIdAsync(Guid socialMediaAccountId)
    {
        var data = await _conversationService.GetBySocialMediaAccountIdAsync(socialMediaAccountId);
        return Ok(ApiResponse<List<ConversationResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni konuşma oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ConversationResponse>>> CreateAsync([FromBody] CreateConversationRequest request)
    {
        var data = await _conversationService.CreateAsync(request);
        var response = ApiResponse<ConversationResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Konuşmayı günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateConversationRequest request)
    {
        await _conversationService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Konuşma başarıyla güncellendi."));
    }

    /// <summary>
    /// Konuşmayı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _conversationService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma başarıyla silindi."));
    }

    /// <summary>
    /// Konuşmayı arşivler.
    /// </summary>
    [HttpPost("{id:guid}/archive")]
    public async Task<ActionResult<ApiResponse<object>>> ArchiveAsync(Guid id)
    {
        await _conversationService.ArchiveAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma arşivlendi."));
    }

    /// <summary>
    /// Konuşmayı arşivden çıkarır.
    /// </summary>
    [HttpPost("{id:guid}/unarchive")]
    public async Task<ActionResult<ApiResponse<object>>> UnarchiveAsync(Guid id)
    {
        await _conversationService.UnarchiveAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma arşivden çıkarıldı."));
    }

    /// <summary>
    /// Konuşmayı engeller.
    /// </summary>
    [HttpPost("{id:guid}/block")]
    public async Task<ActionResult<ApiResponse<object>>> BlockAsync(Guid id)
    {
        await _conversationService.BlockAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma engellendi."));
    }

    /// <summary>
    /// Konuşma engelini kaldırır.
    /// </summary>
    [HttpPost("{id:guid}/unblock")]
    public async Task<ActionResult<ApiResponse<object>>> UnblockAsync(Guid id)
    {
        await _conversationService.UnblockAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma engeli kaldırıldı."));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // PRİVATE HELPER METHODS
    // ══════════════════════════════════════════════════════════════════════════════

    private Guid GetUserIdFromClaims()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? User.FindFirst("userId")?.Value;

        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");
        }

        return userId;
    }
}
