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

    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<AiSettingResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiSettingService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiSettingResponse>>.Success(data));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiSettingResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _aiSettingService.GetByIdAsync(id);
        return Ok(ApiResponse<AiSettingResponse>.Success(data));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<AiSettingResponse>>> CreateAsync([FromBody] CreateAiSettingRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiSettingService.CreateAsync(request);
        return Ok(ApiResponse<AiSettingResponse>.Created(data));
    }

    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAiSettingRequest request, CancellationToken cancellationToken)
    {
        await _aiSettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI ayarı başarıyla güncellendi."));
    }

    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiSettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI ayarı başarıyla silindi."));
    }
}
