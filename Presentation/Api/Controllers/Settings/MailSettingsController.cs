using Application.DTOs.MailSetting;
using Api.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Mail hesapları şifreleriyle birlikte döner ve bu hesaplardan mail atılabilir; bütün uçlar yalnız Sistem Yöneticisi'ne açıktır.</summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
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
    public async Task<ActionResult<ApiResponse<List<MailSettingResponse>>>> GetAllAsync()
    {
        var data = await _mailSettingService.GetAllAsync();
        return Ok(ApiResponse<List<MailSettingResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre mail ayarı getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<MailSettingResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _mailSettingService.GetByIdAsync(id);
        return Ok(ApiResponse<MailSettingResponse>.Success(data));
    }

    /// <summary>
    /// Yeni mail ayarı oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<MailSettingResponse>>> CreateAsync([FromBody] CreateMailSettingRequest request)
    {
        var data = await _mailSettingService.CreateAsync(request);
        var response = ApiResponse<MailSettingResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut mail ayarını günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateMailSettingRequest request)
    {
        await _mailSettingService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Mail ayarı başarıyla güncellendi."));
    }

    /// <summary>
    /// Mail ayarını siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _mailSettingService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Mail ayarı başarıyla silindi."));
    }

    /// <summary>
    /// Belirtilen mail ayarı üzerinden mail gönderir.
    /// </summary>
    [HttpPost("send")]
    public async Task<ActionResult<ApiResponse<SendMailResponse>>> SendMailAsync([FromBody] SendMailRequest request)
    {
        var data = await _mailSettingService.SendMailAsync(request);
        return Ok(ApiResponse<SendMailResponse>.Success(data));
    }
}
