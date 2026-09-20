using Ai.Application.DTOs.AiProviderSetting;
using Ai.Application.Services;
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

    // ══════════════════════════════════════
    //  SETTING DEFINITIONS
    // ══════════════════════════════════════

    /// <summary>
    /// Sağlayıcının ayar tanımlarını (api_key, api_url...) listeler.
    /// </summary>
    [HttpGet("definitions/by-provider/{aiProviderId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiProviderSettingDefinitionResponse>>>> GetDefinitionsByProviderIdAsync(Guid aiProviderId, CancellationToken cancellationToken)
    {
        var data = await _aiProviderSettingService.GetDefinitionsAsync(aiProviderId);
        return Ok(ApiResponse<List<AiProviderSettingDefinitionResponse>>.Success(data));
    }

    /// <summary>
    /// Sağlayıcıya ayar tanımı ekler.
    /// </summary>
    [HttpPost("definitions")]
    public async Task<ActionResult<ApiResponse<AiProviderSettingDefinitionResponse>>> CreateDefinitionAsync([FromBody] CreateAiProviderSettingDefinitionRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiProviderSettingService.CreateDefinitionAsync(request);
        var response = ApiResponse<AiProviderSettingDefinitionResponse>.Created(data);
        return CreatedAtAction("GetDefinitionsByProviderId", new { aiProviderId = data.AiProviderId }, response);
    }

    /// <summary>
    /// Ayar tanımını günceller.
    /// </summary>
    [HttpPost("definitions/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateDefinitionAsync(Guid id, [FromBody] UpdateAiProviderSettingDefinitionRequest request, CancellationToken cancellationToken)
    {
        await _aiProviderSettingService.UpdateDefinitionAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı ayar tanımı başarıyla güncellendi."));
    }

    /// <summary>
    /// Ayar tanımını ve bağlı değerleri siler.
    /// </summary>
    [HttpPost("definitions/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteDefinitionAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiProviderSettingService.DeleteDefinitionAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı ayar tanımı başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  SETTING VALUES
    // ══════════════════════════════════════

    /// <summary>
    /// Sağlayıcının ayar değerlerini listeler.
    /// </summary>
    [HttpGet("by-provider/{aiProviderId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiProviderSettingResponse>>>> GetByProviderIdAsync(Guid aiProviderId, CancellationToken cancellationToken)
    {
        var data = await _aiProviderSettingService.GetByProviderIdAsync(aiProviderId);
        return Ok(ApiResponse<List<AiProviderSettingResponse>>.Success(data));
    }

    /// <summary>
    /// Ayar değerini id ile getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiProviderSettingResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _aiProviderSettingService.GetByIdAsync(id);
        return Ok(ApiResponse<AiProviderSettingResponse>.Success(data));
    }

    /// <summary>
    /// Sağlayıcıya ayar değeri ekler.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<AiProviderSettingResponse>>> CreateAsync([FromBody] CreateAiProviderSettingRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiProviderSettingService.CreateAsync(request);
        var response = ApiResponse<AiProviderSettingResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Ayar değerini günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAiProviderSettingRequest request, CancellationToken cancellationToken)
    {
        await _aiProviderSettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı ayarı başarıyla güncellendi."));
    }

    /// <summary>
    /// Ayar değerini siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiProviderSettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI sağlayıcı ayarı başarıyla silindi."));
    }
}
