using Application.DTOs.AiModel;
using Application.DTOs.Common;
using Application.Services;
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
    public async Task<ActionResult<ApiResponse<PagedResult<AiModelResponse>>>> GetPaged([FromBody] PaginationRequest request)
    {
        var data = await _aiModelService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiModelResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiModelResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _aiModelService.GetByIdAsync(id);
        return Ok(ApiResponse<AiModelResponse>.Success(data));
    }

    [HttpGet("by-provider/{providerId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiModelResponse>>>> GetByProviderIdAsync(Guid providerId)
    {
        var data = await _aiModelService.GetByProviderIdAsync(providerId);
        return Ok(ApiResponse<List<AiModelResponse>>.Success(data));
    }

    [HttpGet("by-code/{modelCode}")]
    public async Task<ActionResult<ApiResponse<AiModelResponse>>> GetByModelCodeAsync(string modelCode)
    {
        var data = await _aiModelService.GetByModelCodeAsync(modelCode);
        return Ok(ApiResponse<AiModelResponse>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<AiModelResponse>>> CreateAsync([FromBody] CreateAiModelRequest request)
    {
        var data = await _aiModelService.CreateAsync(request);
        var response = ApiResponse<AiModelResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAiModelRequest request)
    {
        await _aiModelService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI modeli başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _aiModelService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI modeli başarıyla silindi."));
    }
}
