using Ai.Application.DTOs.PromptAiAssistant;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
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

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<PromptAiAssistantResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _promptAiAssistantService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<PromptAiAssistantResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PromptAiAssistantResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _promptAiAssistantService.GetByIdAsync(id);
        return Ok(ApiResponse<PromptAiAssistantResponse>.Success(data));
    }

    [HttpGet("by-prompt/{promptId:guid}")]
    public async Task<ActionResult<ApiResponse<List<PromptAiAssistantResponse>>>> GetByPromptIdAsync(Guid promptId)
    {
        var data = await _promptAiAssistantService.GetByPromptIdAsync(promptId);
        return Ok(ApiResponse<List<PromptAiAssistantResponse>>.Success(data));
    }

    [HttpGet("by-assistant/{aiAssistantId:guid}")]
    public async Task<ActionResult<ApiResponse<List<PromptAiAssistantResponse>>>> GetByAiAssistantIdAsync(Guid aiAssistantId)
    {
        var data = await _promptAiAssistantService.GetByAiAssistantIdAsync(aiAssistantId);
        return Ok(ApiResponse<List<PromptAiAssistantResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<PromptAiAssistantResponse>>> CreateAsync([FromBody] CreatePromptAiAssistantRequest request)
    {
        var data = await _promptAiAssistantService.CreateAsync(request);
        return Ok(ApiResponse<PromptAiAssistantResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdatePromptAiAssistantRequest request)
    {
        await _promptAiAssistantService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Prompt-Asistan ilişkisi başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _promptAiAssistantService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Prompt-Asistan ilişkisi başarıyla silindi."));
    }
}
