using Application.DTOs.Prompt;
using Application.DTOs.Common;
using Api.Common.Models;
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
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _promptService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<PromptResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _promptService.GetByIdAsync(id);
        return Ok(ApiResponse<PromptResponse>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreatePromptRequest request)
    {
        var data = await _promptService.CreateAsync(request);
        return Ok(ApiResponse<PromptResponse>.Created(data));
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
