using Ai.Application.DTOs.Prompt;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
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

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<PromptResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _promptService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<PromptResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<PromptResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _promptService.GetByIdAsync(id);
        return Ok(ApiResponse<PromptResponse>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<PromptResponse>>> CreateAsync([FromBody] CreatePromptRequest request)
    {
        var data = await _promptService.CreateAsync(request);
        return Ok(ApiResponse<PromptResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdatePromptRequest request)
    {
        await _promptService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Prompt başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _promptService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Prompt başarıyla silindi."));
    }
}
