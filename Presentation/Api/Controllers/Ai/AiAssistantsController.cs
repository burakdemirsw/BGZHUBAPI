using Application.DTOs.AiAssistant;
using Application.DTOs.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiAssistantsController : ControllerBase
{
    private readonly IAiAssistantService _aiAssistantService;

    public AiAssistantsController(IAiAssistantService aiAssistantService)
    {
        _aiAssistantService = aiAssistantService;
    }

    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _aiAssistantService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiAssistantResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _aiAssistantService.GetByIdAsync(id);
        return Ok(ApiResponse<AiAssistantResponse>.Success(data));
    }

    [HttpGet("by-user/{userId:guid}")]
    public async Task<IActionResult> GetByUserIdAsync(Guid userId)
    {
        var data = await _aiAssistantService.GetByUserIdAsync(userId);
        return Ok(ApiResponse<List<AiAssistantResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateAiAssistantRequest request)
    {
        var data = await _aiAssistantService.CreateAsync(request);
        var response = ApiResponse<AiAssistantResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateAiAssistantRequest request)
    {
        await _aiAssistantService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI asistan başarıyla güncellendi."));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _aiAssistantService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI asistan başarıyla silindi."));
    }
}
