using Application.DTOs.Prompt;
using Api.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class PromptsController : ControllerBase
{
    private readonly IPromptService _promptService;

    public PromptsController(IPromptService promptService)
    {
        _promptService = promptService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _promptService.GetAllAsync();
        return Ok(ApiResponse<List<PromptResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _promptService.GetByIdAsync(id);
        return Ok(ApiResponse<PromptResponse>.Success(data));
    }

    [HttpGet("by-assistant/{aiAssistantId:guid}")]
    public async Task<IActionResult> GetByAiAssistantIdAsync(Guid aiAssistantId)
    {
        var data = await _promptService.GetByAiAssistantIdAsync(aiAssistantId);
        return Ok(ApiResponse<List<PromptResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreatePromptRequest request)
    {
        var data = await _promptService.CreateAsync(request);
        var response = ApiResponse<PromptResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdatePromptRequest request)
    {
        await _promptService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Prompt başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _promptService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Prompt başarıyla silindi."));
    }
}
