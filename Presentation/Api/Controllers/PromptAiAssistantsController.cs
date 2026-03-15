using Application.DTOs.PromptAiAssistant;
using Api.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class PromptAiAssistantsController : ControllerBase
{
    private readonly IPromptAiAssistantService _promptAiAssistantService;

    public PromptAiAssistantsController(IPromptAiAssistantService promptAiAssistantService)
    {
        _promptAiAssistantService = promptAiAssistantService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _promptAiAssistantService.GetAllAsync();
        return Ok(ApiResponse<List<PromptAiAssistantResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _promptAiAssistantService.GetByIdAsync(id);
        return Ok(ApiResponse<PromptAiAssistantResponse>.Success(data));
    }

    [HttpGet("by-prompt/{promptId:guid}")]
    public async Task<IActionResult> GetByPromptIdAsync(Guid promptId)
    {
        var data = await _promptAiAssistantService.GetByPromptIdAsync(promptId);
        return Ok(ApiResponse<List<PromptAiAssistantResponse>>.Success(data));
    }

    [HttpGet("by-assistant/{aiAssistantId:guid}")]
    public async Task<IActionResult> GetByAiAssistantIdAsync(Guid aiAssistantId)
    {
        var data = await _promptAiAssistantService.GetByAiAssistantIdAsync(aiAssistantId);
        return Ok(ApiResponse<List<PromptAiAssistantResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreatePromptAiAssistantRequest request)
    {
        var data = await _promptAiAssistantService.CreateAsync(request);
        var response = ApiResponse<PromptAiAssistantResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdatePromptAiAssistantRequest request)
    {
        await _promptAiAssistantService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Prompt-Asistan ilişkisi başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _promptAiAssistantService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Prompt-Asistan ilişkisi başarıyla silindi."));
    }
}
