using Api.Common.Models;
using Application.DTOs.CloudinarySetting;
using Application.Services.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class CloudinarySettingsController : ControllerBase
{
    private readonly ICloudinarySettingService _cloudinarySettingService;

    public CloudinarySettingsController(ICloudinarySettingService cloudinarySettingService)
    {
        _cloudinarySettingService = cloudinarySettingService;
    }

    /// <summary>
    /// Tüm Cloudinary ayarlarını getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<CloudinarySettingResponse>>>> GetAllAsync()
    {
        var data = await _cloudinarySettingService.GetAllAsync();
        return Ok(ApiResponse<List<CloudinarySettingResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre Cloudinary ayarı getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<CloudinarySettingResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _cloudinarySettingService.GetByIdAsync(id);
        return Ok(ApiResponse<CloudinarySettingResponse>.Success(data));
    }

    /// <summary>
    /// Yeni Cloudinary ayarı oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<CloudinarySettingResponse>>> CreateAsync([FromBody] CreateCloudinarySettingRequest request)
    {
        var data = await _cloudinarySettingService.CreateAsync(request);
        var response = ApiResponse<CloudinarySettingResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut Cloudinary ayarını günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateCloudinarySettingRequest request)
    {
        await _cloudinarySettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Cloudinary ayarı başarıyla güncellendi."));
    }

    /// <summary>
    /// Cloudinary ayarını siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _cloudinarySettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Cloudinary ayarı başarıyla silindi."));
    }
}
