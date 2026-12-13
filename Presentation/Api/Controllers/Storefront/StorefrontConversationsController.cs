using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: E-Ticaret AI Asistanı sohbetleri (Sohbetler ekranı). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur;
/// başka şirketin sohbeti bulunamadı sayılır. Canlı güncelleme /hubs/storefront-chat (StorefrontChatHub) üzerindendir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[Route("api/[controller]")]
public class StorefrontConversationsController(
    IStorefrontConversationService conversationService,
    IStorefrontKnowledgeSuggestionService knowledgeSuggestionService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Sohbet listesi (son mesaja göre) ve sekme sayıları: tümü, çevrimiçi, cevap bekleyen, okunmamış, siparişli.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationListResponse>>> GetListAsync(
        [FromBody] StorefrontConversationListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationListResponse>.Success(data));
    }

    /// <summary>Sohbetin mesajları, müşterisi, açık sepeti ve siparişleri.</summary>
    [HttpPost("detail")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationDetailResponse>>> GetDetailAsync(
        [FromBody] StorefrontConversationIdRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.GetDetailAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationDetailResponse>.Success(data));
    }

    /// <summary>Okunmamış ziyaretçi mesajlarını okundu sayar.</summary>
    [HttpPost("read")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> MarkReadAsync(
        [FromBody] StorefrontConversationIdRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.MarkReadAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Temsilci mesajı: ziyaretçi sitedeki sohbet penceresinde görür; sohbette AI açıksa durdurulur.</summary>
    [HttpPost("send")]
    public async Task<ActionResult<ApiResponse<SendStorefrontConversationMessageResponse>>> SendMessageAsync(
        [FromBody] SendStorefrontConversationMessageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.SendMessageAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SendStorefrontConversationMessageResponse>.Success(data));
    }

    /// <summary>Mesajı siler: panelden ve ziyaretçinin sohbet penceresinden kalkar, geri alınamaz.</summary>
    [HttpPost("delete-message")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> DeleteMessageAsync(
        [FromBody] DeleteStorefrontConversationMessageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.DeleteMessageAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Sohbette AI'yı durdurur (isAiPaused: true) ya da yeniden açar ("AI'ya devret").</summary>
    [HttpPost("ai")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> SetAiPausedAsync(
        [FromBody] SetStorefrontConversationAiRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.SetAiPausedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Sohbetin atanabileceği kullanıcılar (şirketin aktif kullanıcıları).</summary>
    [HttpGet("assignees")]
    public async Task<ActionResult<ApiResponse<List<StorefrontAssigneeResponse>>>> GetAssigneesAsync(CancellationToken cancellationToken)
    {
        var data = await conversationService.GetAssigneesAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<StorefrontAssigneeResponse>>.Success(data));
    }

    /// <summary>Sohbeti kullanıcıya atar; assigneeId null ise atamayı kaldırır.</summary>
    [HttpPost("assign")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> AssignAsync(
        [FromBody] AssignStorefrontConversationRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.AssignAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Seçilen sohbetlerden AI ile Bilgi Bankası önerisi çıkarır; hiçbir şey kaydetmez.</summary>
    [HttpPost("suggest-knowledge")]
    public async Task<ActionResult<ApiResponse<SuggestStorefrontKnowledgeResponse>>> SuggestKnowledgeAsync(
        [FromBody] SuggestStorefrontKnowledgeRequest request,
        CancellationToken cancellationToken)
    {
        var data = await knowledgeSuggestionService.SuggestAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SuggestStorefrontKnowledgeResponse>.Success(data));
    }

    /// <summary>Sohbeti arşive kaldırır (isArchived: true) ya da arşivden çıkarır.</summary>
    [HttpPost("archive")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> SetArchivedAsync(
        [FromBody] SetStorefrontConversationArchivedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.SetArchivedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }
}
