using Application.DTOs.Segment;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Communication;

/// <summary>
/// Konuşma-Segment ilişki yönetimi.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ConversationSegmentsController : ControllerBase
{
    private readonly IConversationSegmentService _conversationSegmentService;

    public ConversationSegmentsController(IConversationSegmentService conversationSegmentService)
    {
        _conversationSegmentService = conversationSegmentService;
    }

    /// <summary>
    /// Konuşma-Segment ilişkilerini sayfalanmış olarak getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _conversationSegmentService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ConversationSegmentResponse>>.Success(data));
    }

    /// <summary>
    /// Konuşmaya ait segmentleri getirir.
    /// </summary>
    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<IActionResult> GetByConversationIdAsync(Guid conversationId)
    {
        var data = await _conversationSegmentService.GetByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<ConversationSegmentResponse>>.Success(data));
    }

    /// <summary>
    /// Segmente ait konuşma ilişkilerini getirir.
    /// </summary>
    [HttpGet("by-segment/{segmentId:guid}")]
    public async Task<IActionResult> GetBySegmentIdAsync(Guid segmentId)
    {
        var data = await _conversationSegmentService.GetBySegmentIdAsync(segmentId);
        return Ok(ApiResponse<List<ConversationSegmentResponse>>.Success(data));
    }

    /// <summary>
    /// Konuşmayı segmente ekler.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> AddConversationToSegmentAsync([FromBody] AddConversationToSegmentRequest request)
    {
        var data = await _conversationSegmentService.AddConversationToSegmentAsync(request);
        return Ok(ApiResponse<ConversationSegmentResponse>.Created(data));
    }

    /// <summary>
    /// Birden fazla konuşmayı segmente toplu ekler.
    /// </summary>
    [HttpPost("bulk")]
    public async Task<IActionResult> AddConversationsToSegmentAsync([FromBody] AddConversationsToSegmentRequest request)
    {
        await _conversationSegmentService.AddConversationsToSegmentAsync(request);
        return Ok(ApiResponse<object>.NoContent("Konuşmalar segmente başarıyla eklendi."));
    }

    /// <summary>
    /// Konuşmayı segmentten çıkarır.
    /// </summary>
    [HttpPost("delete/{conversationId:guid}/{segmentId:guid}")]
    public async Task<IActionResult> RemoveConversationFromSegmentAsync(Guid conversationId, Guid segmentId)
    {
        await _conversationSegmentService.RemoveConversationFromSegmentAsync(conversationId, segmentId);
        return Ok(ApiResponse<object>.NoContent("Konuşma segmentten başarıyla çıkarıldı."));
    }

    /// <summary>
    /// Segmentteki tüm konuşmaları çıkarır.
    /// </summary>
    [HttpPost("clear-segment/{segmentId:guid}")]
    public async Task<IActionResult> RemoveAllConversationsFromSegmentAsync(Guid segmentId)
    {
        await _conversationSegmentService.RemoveAllConversationsFromSegmentAsync(segmentId);
        return Ok(ApiResponse<object>.NoContent("Segmentteki tüm konuşmalar başarıyla çıkarıldı."));
    }

    /// <summary>
    /// Konuşmanın tüm segment ilişkilerini kaldırır.
    /// </summary>
    [HttpPost("clear-conversation/{conversationId:guid}")]
    public async Task<IActionResult> RemoveAllSegmentsFromConversationAsync(Guid conversationId)
    {
        await _conversationSegmentService.RemoveAllSegmentsFromConversationAsync(conversationId);
        return Ok(ApiResponse<object>.NoContent("Konuşmanın tüm segment ilişkileri başarıyla kaldırıldı."));
    }
}
