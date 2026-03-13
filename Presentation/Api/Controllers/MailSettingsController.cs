using Application.DTOs.MailSetting;
using Api.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class MailSettingsController : ControllerBase
{
    private readonly IMailSettingService _mailSettingService;

    public MailSettingsController(IMailSettingService mailSettingService)
    {
        _mailSettingService = mailSettingService;
    }

    /// <summary>
    /// Tüm mail ayarlarını getirir.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var data = await _mailSettingService.GetAllAsync();
        return Ok(ApiResponse<List<MailSettingResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre mail ayarı getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id)
    {
        var data = await _mailSettingService.GetByIdAsync(id);
        return Ok(ApiResponse<MailSettingResponse>.Success(data));
    }

    /// <summary>
    /// Uygulamaya ait mail ayarlarını getirir.
    /// </summary>
    [HttpGet("by-application/{applicationId:guid}")]
    public async Task<IActionResult> GetByApplicationIdAsync(Guid applicationId)
    {
        var data = await _mailSettingService.GetByApplicationIdAsync(applicationId);
        return Ok(ApiResponse<List<MailSettingResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni mail ayarı oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateAsync([FromBody] CreateMailSettingRequest request)
    {
        var data = await _mailSettingService.CreateAsync(request);
        var response = ApiResponse<MailSettingResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut mail ayarını günceller.
    /// </summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid id, [FromBody] UpdateMailSettingRequest request)
    {
        await _mailSettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Mail ayarı başarıyla güncellendi."));
    }

    /// <summary>
    /// Mail ayarını siler.
    /// </summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid id)
    {
        await _mailSettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Mail ayarı başarıyla silindi."));
    }

    /// <summary>
    /// Belirtilen mail ayarı üzerinden mail gönderir.
    /// </summary>
    [HttpPost("send")]
    public async Task<IActionResult> SendMailAsync([FromBody] SendMailRequest request)
    {
        var data = await _mailSettingService.SendMailAsync(request);
        return Ok(ApiResponse<SendMailResponse>.Success(data));
    }
}
