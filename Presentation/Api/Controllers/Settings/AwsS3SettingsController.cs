using Api.Common.Models;
using Application.DTOs.AwsS3Setting;
using Application.Services.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AwsS3SettingsController : ControllerBase
{
    private readonly IAwsS3SettingService _awsS3SettingService;

    public AwsS3SettingsController(IAwsS3SettingService awsS3SettingService)
    {
        _awsS3SettingService = awsS3SettingService;
    }

    /// <summary>
    /// Tüm AWS S3 ayarlarını getirir.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<AwsS3SettingResponse>>>> GetAllAsync()
    {
        var data = await _awsS3SettingService.GetAllAsync();
        return Ok(ApiResponse<List<AwsS3SettingResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre AWS S3 ayarı getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AwsS3SettingResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _awsS3SettingService.GetByIdAsync(id);
        return Ok(ApiResponse<AwsS3SettingResponse>.Success(data));
    }

    /// <summary>
    /// Yeni AWS S3 ayarı oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<AwsS3SettingResponse>>> CreateAsync([FromBody] CreateAwsS3SettingRequest request)
    {
        var data = await _awsS3SettingService.CreateAsync(request);
        var response = ApiResponse<AwsS3SettingResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut AWS S3 ayarını günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateAwsS3SettingRequest request)
    {
        await _awsS3SettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("AWS S3 ayarı başarıyla güncellendi."));
    }

    /// <summary>
    /// AWS S3 ayarını siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _awsS3SettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AWS S3 ayarı başarıyla silindi."));
    }
}
