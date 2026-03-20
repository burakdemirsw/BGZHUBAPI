using Application.DTOs.ConversationNote;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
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

    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _service.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ConversationNoteResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<ConversationNoteResponse>.Success(data));
    }

    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<IActionResult> GetByConversationIdAsync(Guid conversationId)
    {
        var data = await _service.GetByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<ConversationNoteResponse>>.Success(data));
    }

    [HttpGet("by-user/{userId:guid}")]
    public async Task<IActionResult> GetByUserIdAsync(Guid userId)
    {
        var data = await _service.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<ConversationNoteResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateConversationNoteRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<ConversationNoteResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateConversationNoteRequest request)
    {
        await _service.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Not başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Not başarıyla silindi."));
    }
}
