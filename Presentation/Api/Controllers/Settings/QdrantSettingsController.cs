using Api.Common.Models;
using Application.DTOs.QdrantSetting;
using Application.Services.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class QdrantSettingsController : ControllerBase
{
    private readonly IQdrantSettingService _qdrantSettingService;

    public QdrantSettingsController(IQdrantSettingService qdrantSettingService)
    {
        _qdrantSettingService = qdrantSettingService;
    }

    /// <summary>
    /// Tüm Qdrant ayarlarını getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<QdrantSettingResponse>>>> GetAllAsync()
    {
        var data = await _qdrantSettingService.GetAllAsync();
        return Ok(ApiResponse<List<QdrantSettingResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre Qdrant ayarı getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<QdrantSettingResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _qdrantSettingService.GetByIdAsync(id);
        return Ok(ApiResponse<QdrantSettingResponse>.Success(data));
    }

    /// <summary>
    /// Yeni Qdrant ayarı oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<QdrantSettingResponse>>> CreateAsync([FromBody] CreateQdrantSettingRequest request)
    {
        var data = await _qdrantSettingService.CreateAsync(request);
        var response = ApiResponse<QdrantSettingResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut Qdrant ayarını günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateQdrantSettingRequest request)
    {
        await _qdrantSettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Qdrant ayarı başarıyla güncellendi."));
    }

    /// <summary>
    /// Qdrant ayarını siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _qdrantSettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Qdrant ayarı başarıyla silindi."));
    }
}
