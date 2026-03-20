using Application.DTOs.AiProvider;
using Application.DTOs.Common;
using Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiProvidersController : ControllerBase
{
    private readonly IAiProviderService _aiProviderService;

    public AiProvidersController(IAiProviderService aiProviderService)
    {
        _aiProviderService = aiProviderService;
    }

    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _aiProviderService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiProviderResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _aiProviderService.GetByIdAsync(id);
        return Ok(ApiResponse<AiProviderResponse>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateAiProviderRequest request)
    {
        var data = await _aiProviderService.CreateAsync(request);
        var response = ApiResponse<AiProviderResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateAiProviderRequest request)
    {
        await _aiProviderService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı başarıyla güncellendi."));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _aiProviderService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı başarıyla silindi."));
    }
}
