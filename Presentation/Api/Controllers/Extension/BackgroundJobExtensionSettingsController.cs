using Extension.Application.DTOs.BackgroundJobExtensionSettings;
using Extension.Application.Services;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Extension;

/// <summary>
/// Arka plan işi parametresi ↔ extension ayar tanımı bağları (dbo.BackgroundJobExtensionSettings). Bağlı parametrenin
/// değeri şirket bazında, o extension'daki ayarın şirket değeriyle ezilir (ör. MARKETPLACE_QUESTION_SYNC.IsCompanySyncEnabled
/// ↔ trendyol.question_sync_enabled).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/background-jobs/{code}/setting-definitions/{settingKey}/extension-settings")]
public class BackgroundJobExtensionSettingsController : ControllerBase
{
    private readonly IBackgroundJobExtensionSettingService _service;

    public BackgroundJobExtensionSettingsController(IBackgroundJobExtensionSettingService service)
    {
        _service = service;
    }

    /// <summary>
    /// İş parametresinin bağlı olduğu extension ayar tanımlarını listeler.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<BackgroundJobExtensionSettingResponse>>>> GetLinksAsync(string code, string settingKey, CancellationToken cancellationToken)
    {
        var data = await _service.GetLinksAsync(code, settingKey, cancellationToken);
        return Ok(ApiResponse<List<BackgroundJobExtensionSettingResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İş parametresini bir extension ayar tanımına bağlar; bir extension'da parametrenin tek karşılığı olur.
    /// </summary>
    [SystemAdminRequired]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<BackgroundJobExtensionSettingResponse>>> AddLinkAsync(string code, string settingKey, [FromBody] CreateBackgroundJobExtensionSettingRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.AddLinkAsync(code, settingKey, request, cancellationToken);
        return Ok(ApiResponse<BackgroundJobExtensionSettingResponse>.Created(data));
    }

    /// <summary>
    /// Bağı kaldırır; o extension'da parametre iş seviyesindeki değere döner.
    /// </summary>
    [SystemAdminRequired]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> RemoveLinkAsync(string code, string settingKey, Guid id, CancellationToken cancellationToken)
    {
        await _service.RemoveLinkAsync(id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Bağ kaldırıldı."));
    }
}
