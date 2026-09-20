using Ai.Application.DTOs.ConversationNote;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Not yönetimi API'si (ConversationNotes alias)
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class NotesController : ControllerBase
{
    private readonly IConversationNoteService _service;

    public NotesController(IConversationNoteService service)
    {
        _service = service;
    }

    /// <summary>
    /// Notları sayfalanmış olarak getirir. CompanyId zorunludur.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ConversationNoteResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        if (request.CompanyId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", 400));

        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ConversationNoteResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre not getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ConversationNoteResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<ConversationNoteResponse>.Success(data));
    }

    /// <summary>
    /// Konuşmaya ait notları getirir.
    /// </summary>
    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationNoteResponse>>>> GetByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var data = await _service.GetByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<ConversationNoteResponse>>.Success(data));
    }

    /// <summary>
    /// Kullanıcıya ait notları getirir.
    /// </summary>
    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationNoteResponse>>>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var data = await _service.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<ConversationNoteResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni not oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ConversationNoteResponse>>> CreateAsync([FromBody] CreateConversationNoteRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.CreateAsync(request);
        var response = ApiResponse<ConversationNoteResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    /// <summary>
    /// Notu günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateConversationNoteRequest request, CancellationToken cancellationToken)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Not başarıyla güncellendi."));
    }

    /// <summary>
    /// Notu siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Not başarıyla silindi."));
    }
}
