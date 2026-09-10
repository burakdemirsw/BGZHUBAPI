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
    private readonly IAiChatService _aiChatService;

    public ConversationsController(IConversationService conversationService, IAiChatService aiChatService)
    {
        _conversationService = conversationService;
        _aiChatService = aiChatService;
    }
    /// <summary>
    /// Yeni bir konuşma oluşturur ve oluşturulan konuşmanın tam detayını döner.
    /// </summary>
    [HttpPost("create-conversation")]
    public async Task<ActionResult<ApiResponse<ConversationMessagesResponse>>> CreateConversationAsync([FromBody] CreateTestConversationRequest request)
    {
        var userId = GetUserIdFromClaims();
        var conversationId = await _conversationService.CreateConversationAsync(request.CompanyId, userId, request.FirstName, request.LastName);
        var data = await _conversationService.GetConversationMessagesAsync(userId, conversationId);
        return Ok(ApiResponse<ConversationMessagesResponse>.Created(data));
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

    /// <summary>
    /// Conversation içine kullanıcı mesajını kaydeder, AI yanıtını üretir ve güncel konuşma detayını döner.
    /// </summary>
    [HttpPost("{conversationId:guid}/reply")]
    public async Task<ActionResult<ApiResponse<ConversationMessagesResponse>>> ReplyAsync(
        Guid conversationId,
        [FromBody] ConversationReplyRequest request)
    {
        if (request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<ConversationMessagesResponse>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(ApiResponse<ConversationMessagesResponse>.Fail("Message zorunludur.", 400));

        var userId = GetUserIdFromClaims();

        var aiResponse = await _aiChatService.SendMessageAsync(new AiChatRequest(
            ConversationId: conversationId,
            CompanyId: request.CompanyId,
            Message: request.Message,
            UserId: userId,
            AssistantId: request.AssistantId,
            File: request.File,
            FileType: request.FileType));

        if (!aiResponse.Success)
        {
            var message = string.IsNullOrWhiteSpace(aiResponse.Error)
                ? "AI yanıtı üretilemedi."
                : aiResponse.Error;

            return BadRequest(ApiResponse<ConversationMessagesResponse>.Fail(message, 400));
        }

        var data = await _conversationService.GetConversationMessagesAsync(userId, conversationId);
        return Ok(ApiResponse<ConversationMessagesResponse>.Success(data));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CRUD ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Konuşmaları sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ConversationResponse>>>> GetPaged([FromBody] PaginationRequest request)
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
    /// Şirkete ait konuşmaları getirir.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationResponse>>>> GetByCompanyIdAsync(Guid companyId)
    {
        var data = await _conversationService.GetByCompanyIdAsync(companyId);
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

    /// <summary>
    /// Konuşmayı favorilere ekler.
    /// </summary>
    [HttpPost("{id:guid}/favorite")]
    public async Task<ActionResult<ApiResponse<object>>> FavoriteAsync(Guid id)
    {
        await _conversationService.FavoriteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma favorilere eklendi."));
    }

    /// <summary>
    /// Konuşmayı favorilerden çıkarır.
    /// </summary>
    [HttpPost("{id:guid}/unfavorite")]
    public async Task<ActionResult<ApiResponse<object>>> UnfavoriteAsync(Guid id)
    {
        await _conversationService.UnfavoriteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma favorilerden çıkarıldı."));
    }

    /// <summary>
    /// Konuşmayı kilitler.
    /// </summary>
    [HttpPost("{id:guid}/lock")]
    public async Task<ActionResult<ApiResponse<object>>> LockAsync(Guid id)
    {
        await _conversationService.LockAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma kilitlendi."));
    }

    /// <summary>
    /// Konuşma kilidini kaldırır.
    /// </summary>
    [HttpPost("{id:guid}/unlock")]
    public async Task<ActionResult<ApiResponse<object>>> UnlockAsync(Guid id)
    {
        await _conversationService.UnlockAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma kilidi kaldırıldı."));
    }

    /// <summary>
    /// Konuşmayı satış temsilcisine aktarır.
    /// </summary>
    [HttpPost("{id:guid}/escalate")]
    public async Task<ActionResult<ApiResponse<object>>> EscalateToHumanAsync(Guid id)
    {
        await _conversationService.EscalateToHumanAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma satış temsilcisine aktarıldı."));
    }

    /// <summary>
    /// Konuşmayı satış temsilcisinden geri alır (AI'a devreder).
    /// </summary>
    [HttpPost("{id:guid}/unescalate")]
    public async Task<ActionResult<ApiResponse<object>>> UnescalateToHumanAsync(Guid id)
    {
        await _conversationService.UnescalateToHumanAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma AI'a geri devredildi."));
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

public record ConversationReplyRequest(
    Guid CompanyId,
    string Message,
    Guid? AssistantId = null,
    string? File = null,
    string? FileType = null);
