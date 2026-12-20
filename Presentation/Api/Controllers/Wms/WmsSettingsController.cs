using Api.Common.Models;
using Api.Common;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Setting;
using Wms.Application.Services;

namespace Api.Controllers.Wms;

/// <summary>
/// WMS ayarları: kategori → tanım → şirket değeri. Hangi ayarın var olduğu veritabanındadır;
/// bu uçlar şirketin değerlerini okur ve yazar.
/// </summary>
[CompanyAccessRequired]
[Route("api/wms/settings")]
public class WmsSettingsController : WmsControllerBase
{
    private readonly IWmsSettingService _service;

    public WmsSettingsController(IWmsSettingService service)
    {
        _service = service;
    }

    /// <summary>
    /// Şirketin ayarlarını kategori kırılımıyla sayfalayarak getirir (değer yoksa varsayılan).
    /// SearchTerm kategori adında ve ayar anahtarlarında arar.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<WmsSettingCategoryResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetPagedAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WmsSettingCategoryResponse>>.Success(data, data.TotalCount));
    }

    /// <summary>Tek ayarın şirketteki değerini getirir.</summary>
    [HttpGet("{companyId:guid}/{settingKey}")]
    public async Task<ActionResult<ApiResponse<string?>>> GetValue(Guid companyId, string settingKey, CancellationToken cancellationToken)
    {
        var data = await _service.GetValueAsync(companyId, settingKey, cancellationToken);
        return Ok(ApiResponse<string?>.Success(data));
    }

    /// <summary>Şirket değerini yazar; değer boş gönderilirse ayar varsayılanına döner.</summary>
    [MenuAccessRequired(MenuUrls.WmsSettings)]
    [HttpPut]
    public async Task<ActionResult<ApiResponse<WmsSettingResponse>>> Upsert([FromBody] UpsertWmsCompanySettingRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.UpsertAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsSettingResponse>.Success(data));
    }
}
