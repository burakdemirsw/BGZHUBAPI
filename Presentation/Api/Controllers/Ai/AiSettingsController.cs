using Application.DTOs.AiSetting;
using Application.DTOs.Common;
using Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiSettingsController : ControllerBase
{
    private readonly IAiSettingService _aiSettingService;

    public AiSettingsController(IAiSettingService aiSettingService)
    {
        _aiSettingService = aiSettingService;
    }

    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PaginationRequest request)
    {
        var data = await _aiSettingService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiSettingResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _aiSettingService.GetByIdAsync(id);
        return Ok(ApiResponse<AiSettingResponse>.Success(data));
    }

    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateAiSettingRequest request)
    {
        var data = await _aiSettingService.CreateAsync(request);
        var response = ApiResponse<AiSettingResponse>.Created(data);
        return CreatedAtAction(nameof(GetByIdAsync), new { id = data.Id }, response);
    }

    [HttpPost("{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateAiSettingRequest request)
    {
        await _aiSettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI ayarı başarıyla güncellendi."));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _aiSettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI ayarı başarıyla silindi."));
    }
}
