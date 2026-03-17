using Application.DTOs.ConversationNote;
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
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _service.GetAllAsync();
        return Ok(ApiResponse<List<ConversationNoteResponse>>.Success(data));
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

    [HttpGet("by-note/{noteId:guid}")]
    public async Task<IActionResult> GetByNoteIdAsync(Guid noteId)
    {
        var data = await _service.GetByNoteIdAsync(noteId);
        return Ok(ApiResponse<List<ConversationNoteResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateConversationNoteRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<ConversationNoteResponse>.Created(data));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma notu başarıyla silindi."));
    }
}
