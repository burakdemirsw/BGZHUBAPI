using Ai.Application.DTOs.ConversationNote;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ConversationNotesController : ControllerBase
{
    private readonly IConversationNoteService _service;

    public ConversationNotesController(IConversationNoteService service)
    {
        _service = service;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ConversationNoteResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ConversationNoteResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ConversationNoteResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<ConversationNoteResponse>.Success(data));
    }

    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationNoteResponse>>>> GetByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var data = await _service.GetByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<ConversationNoteResponse>>.Success(data));
    }

    [HttpGet("by-user/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationNoteResponse>>>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var data = await _service.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<ConversationNoteResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ConversationNoteResponse>>> CreateAsync([FromBody] CreateConversationNoteRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<ConversationNoteResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateConversationNoteRequest request, CancellationToken cancellationToken)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Not başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Not başarıyla silindi."));
    }
}
