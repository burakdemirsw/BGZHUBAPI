using Application.DTOs.AiProviderSetting;
using Application.DTOs.Common;
using Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiProviderSettingsController : ControllerBase
{
    private readonly IAiProviderSettingService _aiProviderSettingService;

    public AiProviderSettingsController(IAiProviderSettingService aiProviderSettingService)
    {
        _aiProviderSettingService = aiProviderSettingService;
    }

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<AiProviderSettingResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiProviderSettingService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiProviderSettingResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiProviderSettingResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _aiProviderSettingService.GetByIdAsync(id);
        return Ok(ApiResponse<AiProviderSettingResponse>.Success(data));
    }

    [HttpGet("by-provider/{providerId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiProviderSettingResponse>>>> GetByProviderIdAsync(Guid providerId, CancellationToken cancellationToken)
    {
        var data = await _aiProviderSettingService.GetByProviderIdAsync(providerId);
        return Ok(ApiResponse<List<AiProviderSettingResponse>>.Success(data));
    }

    [HttpGet("by-setting/{settingId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiProviderSettingResponse>>>> GetBySettingIdAsync(Guid settingId, CancellationToken cancellationToken)
    {
        var data = await _aiProviderSettingService.GetBySettingIdAsync(settingId);
        return Ok(ApiResponse<List<AiProviderSettingResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<AiProviderSettingResponse>>> CreateAsync([FromBody] CreateAiProviderSettingRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiProviderSettingService.CreateAsync(request);
        var response = ApiResponse<AiProviderSettingResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAiProviderSettingRequest request, CancellationToken cancellationToken)
    {
        await _aiProviderSettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı ayarı başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiProviderSettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı ayarı başarıyla silindi."));
    }
}
