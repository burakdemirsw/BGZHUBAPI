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

    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _aiProviderSettingService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiProviderSettingResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _aiProviderSettingService.GetByIdAsync(id);
        return Ok(ApiResponse<AiProviderSettingResponse>.Success(data));
    }

    [HttpGet("by-provider/{providerId:guid}")]
    public async Task<IActionResult> GetByProviderIdAsync(Guid providerId)
    {
        var data = await _aiProviderSettingService.GetByProviderIdAsync(providerId);
        return Ok(ApiResponse<List<AiProviderSettingResponse>>.Success(data));
    }

    [HttpGet("by-setting/{settingId:guid}")]
    public async Task<IActionResult> GetBySettingIdAsync(Guid settingId)
    {
        var data = await _aiProviderSettingService.GetBySettingIdAsync(settingId);
        return Ok(ApiResponse<List<AiProviderSettingResponse>>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateAiProviderSettingRequest request)
    {
        var data = await _aiProviderSettingService.CreateAsync(request);
        var response = ApiResponse<AiProviderSettingResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateAiProviderSettingRequest request)
    {
        await _aiProviderSettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı ayarı başarıyla güncellendi."));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _aiProviderSettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı ayarı başarıyla silindi."));
    }
}
