using Ai.Application.DTOs.ConversationListDescription;
using Ai.Application.DTOs.ConversationList;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Konuşma listesi yönetimi API'si.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ConversationListsController : ControllerBase
{
    private readonly IConversationListService _service;

    public ConversationListsController(IConversationListService service)
    {
        _service = service;
    }

    // ══════════════════════════════════════
    //  LİSTE TANIMLARI (ConversationListDescription)
    // ══════════════════════════════════════

    /// <summary>
    /// Liste tanımlarını sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("descriptions/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ConversationListDescriptionResponse>>>> GetListDescriptionsPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetListDescriptionsPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ConversationListDescriptionResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre liste tanımı getirir.
    /// </summary>
    [HttpGet("descriptions/{id:guid}")]
    public async Task<ActionResult<ApiResponse<ConversationListDescriptionResponse>>> GetListDescriptionByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _service.GetListDescriptionByIdAsync(id);
        return Ok(ApiResponse<ConversationListDescriptionResponse>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait liste tanımlarını getirir.
    /// </summary>
    [HttpGet("descriptions/by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationListDescriptionResponse>>>> GetListDescriptionsByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var data = await _service.GetListDescriptionsByUserIdAsync(userId);
        return Ok(ApiResponse<List<ConversationListDescriptionResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni liste tanımı oluşturur.
    /// </summary>
    [HttpPost("descriptions")]
    public async Task<ActionResult<ApiResponse<ConversationListDescriptionResponse>>> CreateListDescriptionAsync([FromBody] CreateConversationListDescriptionRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.CreateListDescriptionAsync(request);
        var response = ApiResponse<ConversationListDescriptionResponse>.Created(data);
        return CreatedAtAction("GetListDescriptionById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Liste tanımını günceller.
    /// </summary>
    [HttpPost("descriptions/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateListDescriptionAsync(Guid id, [FromBody] UpdateConversationListDescriptionRequest request, CancellationToken cancellationToken)
    {
        await _service.UpdateListDescriptionAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Liste tanımı başarıyla güncellendi."));
    }

    /// <summary>
    /// Liste tanımını siler.
    /// </summary>
    [HttpPost("descriptions/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteListDescriptionAsync(Guid id, CancellationToken cancellationToken)
    {
        await _service.DeleteListDescriptionAsync(id);
        return Ok(ApiResponse<object>.NoContent("Liste tanımı başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  KONUŞMA-LİSTE İLİŞKİLERİ
    // ══════════════════════════════════════

    /// <summary>
    /// Listeye ait konuşmaları getirir.
    /// </summary>
    [HttpGet("by-list/{listId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationListResponse>>>> GetConversationsByListIdAsync(Guid listId, CancellationToken cancellationToken)
    {
        var data = await _service.GetConversationsByListIdAsync(listId);
        return Ok(ApiResponse<List<ConversationListResponse>>.Success(data));
    }

    /// <summary>
    /// Konuşmaya ait listeleri getirir.
    /// </summary>
    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationListResponse>>>> GetListsByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var data = await _service.GetListsByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<ConversationListResponse>>.Success(data));
    }

    /// <summary>
    /// Konuşmayı listeye ekler.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ConversationListResponse>>> AddConversationToListAsync([FromBody] AddConversationToListRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.AddConversationToListAsync(request);
        return Ok(ApiResponse<ConversationListResponse>.Created(data));
    }

    /// <summary>
    /// Birden fazla konuşmayı listeye toplu ekler.
    /// </summary>
    [HttpPost("bulk")]
    public async Task<ActionResult<ApiResponse<object>>> AddConversationsToListAsync([FromBody] AddConversationsToListRequest request, CancellationToken cancellationToken)
    {
        await _service.AddConversationsToListAsync(request);
        return Ok(ApiResponse<object>.NoContent("Konuşmalar listeye başarıyla eklendi."));
    }

    /// <summary>
    /// Konuşmayı listeden çıkarır.
    /// </summary>
    [HttpPost("delete/{conversationId:guid}/{listId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> RemoveConversationFromListAsync(Guid conversationId, Guid listId, CancellationToken cancellationToken)
    {
        await _service.RemoveConversationFromListAsync(conversationId, listId);
        return Ok(ApiResponse<object>.NoContent("Konuşma listeden başarıyla çıkarıldı."));
    }

    /// <summary>
    /// Listedeki tüm konuşmaları çıkarır.
    /// </summary>
    [HttpPost("clear-list/{listId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> RemoveAllConversationsFromListAsync(Guid listId, CancellationToken cancellationToken)
    {
        await _service.RemoveAllConversationsFromListAsync(listId);
        return Ok(ApiResponse<object>.NoContent("Listedeki tüm konuşmalar başarıyla çıkarıldı."));
    }

    /// <summary>
    /// Konuşmanın tüm liste ilişkilerini kaldırır.
    /// </summary>
    [HttpPost("clear-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> RemoveAllListsFromConversationAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        await _service.RemoveAllListsFromConversationAsync(conversationId);
        return Ok(ApiResponse<object>.NoContent("Konuşmanın tüm liste ilişkileri başarıyla kaldırıldı."));
    }
}
