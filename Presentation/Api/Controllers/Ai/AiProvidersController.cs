using Ai.Application.DTOs.AiProvider;
using Application.DTOs.Common;
using Ai.Application.Services;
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

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<AiProviderResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiProviderService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiProviderResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiProviderResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _aiProviderService.GetByIdAsync(id);
        return Ok(ApiResponse<AiProviderResponse>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<AiProviderResponse>>> CreateAsync([FromBody] CreateAiProviderRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiProviderService.CreateAsync(request);
        var response = ApiResponse<AiProviderResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAiProviderRequest request, CancellationToken cancellationToken)
    {
        await _aiProviderService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiProviderService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı başarıyla silindi."));
    }
}
