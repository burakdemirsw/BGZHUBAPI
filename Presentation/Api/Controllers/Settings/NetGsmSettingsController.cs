using Application.DTOs.NetGsmSetting;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class NetGsmSettingsController : ControllerBase
{
    private readonly INetGsmSettingService _netGsmSettingService;

    public NetGsmSettingsController(INetGsmSettingService netGsmSettingService)
    {
        _netGsmSettingService = netGsmSettingService;
    }

    /// <summary>
    /// Tüm NetGSM ayarlarını getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _netGsmSettingService.GetAllAsync();
        return Ok(ApiResponse<List<NetGsmSettingResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre NetGSM ayarı getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _netGsmSettingService.GetByIdAsync(id);
        return Ok(ApiResponse<NetGsmSettingResponse>.Success(data));
    }

    /// <summary>
    /// Uygulamaya ait NetGSM ayarlarını getirir.
    /// </summary>
    [HttpGet("by-application/{IntegrationId:guid}")]
    public async Task<IActionResult> GetByApplicationIdAsync(Guid IntegrationId)
    {
        var data = await _netGsmSettingService.GetByApplicationIdAsync(IntegrationId);
        return Ok(ApiResponse<List<NetGsmSettingResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni NetGSM ayarı oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateNetGsmSettingRequest request)
    {
        var data = await _netGsmSettingService.CreateAsync(request);
        var response = ApiResponse<NetGsmSettingResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut NetGSM ayarını günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateNetGsmSettingRequest request)
    {
        await _netGsmSettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("NetGSM ayarı başarıyla güncellendi."));
    }

    /// <summary>
    /// NetGSM ayarını siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _netGsmSettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("NetGSM ayarı başarıyla silindi."));
    }
}
