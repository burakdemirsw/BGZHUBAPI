using Ai.Application.DTOs.AiModelSetting;
using Ai.Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiModelSettingsController : ControllerBase
{
    private readonly IAiModelSettingService _aiModelSettingService;

    public AiModelSettingsController(IAiModelSettingService aiModelSettingService)
    {
        _aiModelSettingService = aiModelSettingService;
    }

    // ══════════════════════════════════════
    //  SETTING DEFINITIONS
    // ══════════════════════════════════════

    /// <summary>
    /// Modelin ayar tanımlarını (temperature, top_p...) listeler.
    /// </summary>
    [HttpGet("definitions/by-model/{aiModelId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiModelSettingDefinitionResponse>>>> GetDefinitionsByModelIdAsync(Guid aiModelId, CancellationToken cancellationToken)
    {
        var data = await _aiModelSettingService.GetDefinitionsAsync(aiModelId);
        return Ok(ApiResponse<List<AiModelSettingDefinitionResponse>>.Success(data));
    }

    /// <summary>
    /// Modele ayar tanımı ekler.
    /// </summary>
    [HttpPost("definitions")]
    public async Task<ActionResult<ApiResponse<AiModelSettingDefinitionResponse>>> CreateDefinitionAsync([FromBody] CreateAiModelSettingDefinitionRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiModelSettingService.CreateDefinitionAsync(request);
        var response = ApiResponse<AiModelSettingDefinitionResponse>.Created(data);
        return CreatedAtAction("GetDefinitionsByModelId", new { aiModelId = data.AiModelId }, response);
    }

    /// <summary>
    /// Ayar tanımını günceller.
    /// </summary>
    [HttpPost("definitions/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateDefinitionAsync(Guid id, [FromBody] UpdateAiModelSettingDefinitionRequest request, CancellationToken cancellationToken)
    {
        await _aiModelSettingService.UpdateDefinitionAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI model ayar tanımı başarıyla güncellendi."));
    }

    /// <summary>
    /// Ayar tanımını ve bağlı değerleri siler.
    /// </summary>
    [HttpPost("definitions/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteDefinitionAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiModelSettingService.DeleteDefinitionAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI model ayar tanımı başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  SETTING VALUES
    // ══════════════════════════════════════

    /// <summary>
    /// Modelin ayar değerlerini listeler.
    /// </summary>
    [HttpGet("by-model/{aiModelId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiModelSettingResponse>>>> GetByModelIdAsync(Guid aiModelId, CancellationToken cancellationToken)
    {
        var data = await _aiModelSettingService.GetByModelIdAsync(aiModelId);
        return Ok(ApiResponse<List<AiModelSettingResponse>>.Success(data));
    }

    /// <summary>
    /// Ayar değerini id ile getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiModelSettingResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _aiModelSettingService.GetByIdAsync(id);
        return Ok(ApiResponse<AiModelSettingResponse>.Success(data));
    }

    /// <summary>
    /// Modele ayar değeri ekler.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<AiModelSettingResponse>>> CreateAsync([FromBody] CreateAiModelSettingRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiModelSettingService.CreateAsync(request);
        var response = ApiResponse<AiModelSettingResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Ayar değerini günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAiModelSettingRequest request, CancellationToken cancellationToken)
    {
        await _aiModelSettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AI model ayarı başarıyla güncellendi."));
    }

    /// <summary>
    /// Ayar değerini siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiModelSettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI model ayarı başarıyla silindi."));
    }
}
