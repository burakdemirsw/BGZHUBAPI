using Ai.Application.DTOs.ConversationTag;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ConversationTagsController : ControllerBase
{
    private readonly IConversationTagService _service;

    public ConversationTagsController(IConversationTagService service)
    {
        _service = service;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ConversationTagResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ConversationTagResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ConversationTagResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<ConversationTagResponse>.Success(data));
    }

    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationTagResponse>>>> GetByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var data = await _service.GetByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<ConversationTagResponse>>.Success(data));
    }

    [HttpGet("by-tag/{tagId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationTagResponse>>>> GetByTagIdAsync(Guid tagId, CancellationToken cancellationToken)
    {
        var data = await _service.GetByTagIdAsync(tagId);
        return Ok(ApiResponse<List<ConversationTagResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ConversationTagResponse>>> CreateAsync([FromBody] CreateConversationTagRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<ConversationTagResponse>.Created(data));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma etiketi başarıyla silindi."));
    }
}
