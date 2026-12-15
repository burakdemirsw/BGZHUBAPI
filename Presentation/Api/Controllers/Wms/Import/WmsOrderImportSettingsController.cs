using Api.Common.Models;
using Api.Common;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;
using Wms.Domain.Entities;

namespace Api.Controllers.Wms.Import;

/// <summary>
/// Şirket + extension bazlı sipariş aktarım ayarları. Süreç kodu, ofis/depo, müşteri eşleştirme
/// kuralları, KDV oranları, otomatik açma davranışı ve senkron penceresi buradan yönetilir.
/// ExtensionCode boş bırakılan satır şirketin tüm mağazaları için varsayılandır.
/// </summary>
[WmsRecordAccessRequired(typeof(WmsOrderImportSetting))]
[Route("api/wms/order-import-settings")]
public class WmsOrderImportSettingsController : WmsControllerBase
{
    private readonly IWmsOrderImportSettingService _service;

    public WmsOrderImportSettingsController(IWmsOrderImportSettingService service)
    {
        _service = service;
    }

    /// <summary>
    /// Şirketin ayar satırlarını sayfalayarak getirir (SearchTerm ile arama, SortBy/SortDescending ile sıralama).
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<WmsOrderImportSettingResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetPagedAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WmsOrderImportSettingResponse>>.Success(data, data.TotalCount));
    }

    /// <summary>Tek ayar satırını getirir.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<WmsOrderImportSettingResponse>>> GetById(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<WmsOrderImportSettingResponse>.Success(data));
    }

    /// <summary>
    /// Mağazada aktarımın kullanacağı çözülmüş ayar setini döner (extension satırı → şirket satırı → appsettings).
    /// </summary>
    [HttpGet("resolved/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<WmsResolvedOrderImportSettings>>> GetResolved(Guid companyId, [FromQuery] string? extensionCode, CancellationToken cancellationToken)
    {
        var data = await _service.ResolveAsync(companyId, extensionCode, cancellationToken);
        return Ok(ApiResponse<WmsResolvedOrderImportSettings>.Success(data));
    }

    /// <summary>Yeni ayar satırı açar.</summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<WmsOrderImportSettingResponse>>> Create([FromBody] CreateWmsOrderImportSettingRequest request)
    {
        var data = await _service.CreateAsync(request, RequiredUserId);
        var response = ApiResponse<WmsOrderImportSettingResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>Ayar satırını günceller.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Update(Guid id, [FromBody] UpdateWmsOrderImportSettingRequest request)
    {
        await _service.UpdateAsync(id, request, RequiredUserId);
        return Ok(ApiResponse<object>.NoContent("Sipariş aktarım ayarı güncellendi."));
    }

    /// <summary>Ayar satırını siler; aktarım bir üst seviyedeki ayara düşer.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Sipariş aktarım ayarı silindi."));
    }
}
