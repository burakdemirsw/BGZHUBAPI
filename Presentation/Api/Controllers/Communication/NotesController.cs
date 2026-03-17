using Application.DTOs.Note;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class NotesController : ControllerBase
{
    private readonly INoteService _service;

    public NotesController(INoteService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _service.GetAllAsync();
        return Ok(ApiResponse<List<NoteResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<NoteResponse>.Success(data));
    }

    [HttpGet("by-user/{userId:guid}")]
    public async Task<IActionResult> GetByUserIdAsync(Guid userId)
    {
        var data = await _service.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<NoteResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateNoteRequest request)
    {
        var data = await _service.CreateAsync(request);
        return Ok(ApiResponse<NoteResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateNoteRequest request)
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
