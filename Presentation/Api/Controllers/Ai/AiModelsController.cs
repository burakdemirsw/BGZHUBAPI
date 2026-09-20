using Ai.Application.DTOs.AiModel;
using Application.DTOs.Common;
using Ai.Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiModelsController : ControllerBase
{
    private readonly IAiModelService _aiModelService;

    public AiModelsController(IAiModelService aiModelService)
    {
        _aiModelService = aiModelService;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<AiModelResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiModelService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiModelResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiModelResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _aiModelService.GetByIdAsync(id);
        return Ok(ApiResponse<AiModelResponse>.Success(data));
    }

    [HttpGet("by-provider/{providerId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiModelResponse>>>> GetByProviderIdAsync(Guid providerId, CancellationToken cancellationToken)
    {
        var data = await _aiModelService.GetByProviderIdAsync(providerId);
        return Ok(ApiResponse<List<AiModelResponse>>.Success(data));
    }

    [HttpGet("by-code/{modelCode}")]
    public async Task<ActionResult<ApiResponse<AiModelResponse>>> GetByModelCodeAsync(string modelCode, CancellationToken cancellationToken)
    {
        var data = await _aiModelService.GetByModelCodeAsync(modelCode);
        return Ok(ApiResponse<AiModelResponse>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<AiModelResponse>>> CreateAsync([FromBody] CreateAiModelRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiModelService.CreateAsync(request);
        return Ok(ApiResponse<AiModelResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAiModelRequest request, CancellationToken cancellationToken)
    {
        await _aiModelService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI modeli başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiModelService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI modeli başarıyla silindi."));
    }
}
