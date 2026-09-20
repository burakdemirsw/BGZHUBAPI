using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;

namespace Api.Controllers.Wms;

/// <summary>
/// Pazaryeri / website siparişlerini WMS'e aktarma uçları. Aktarım müşteri kartını, iletişim ve adreslerini,
/// ürün / renk / beden / barkodu, sipariş başlığını, satırlarını, tutarlarını ve kargo bilgisini ilgili tablolara açar.
/// </summary>
[Route("api/wms/order-import")]
public class WmsOrderImportController : WmsControllerBase
{
    private readonly IWmsOrderSyncService _syncService;
    private readonly IWmsOrderImportService _importService;

    public WmsOrderImportController(IWmsOrderSyncService syncService, IWmsOrderImportService importService)
    {
        _syncService = syncService;
        _importService = importService;
    }

    /// <summary>
    /// Şirketin aktif mağazalarından (veya tek sağlayıcıdan) sipariş çeker ve aktarır.
    /// Tarih verilmezse WmsSyncStates'teki kaldığı yerden devam eder.
    /// </summary>
    [HttpPost("sync")]
    public async Task<ActionResult<ApiResponse<List<WmsOrderSyncResult>>>> SyncAsync([FromBody] WmsOrderSyncRequest request, CancellationToken cancellationToken)
    {
        var data = await _syncService.SyncCompanyAsync(request, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<WmsOrderSyncResult>>.Success(data, data.Count));
    }

    /// <summary>
    /// Tek siparişi sağlayıcıdan numarasıyla çekip aktarır (pakete bölünmüş siparişte birden fazla kayıt döner).
    /// </summary>
    [HttpPost("import-by-number")]
    public async Task<ActionResult<ApiResponse<List<WmsOrderImportResult>>>> ImportByOrderNumberAsync([FromBody] WmsImportOrderByNumberRequest request, CancellationToken cancellationToken)
    {
        var data = await _syncService.ImportByOrderNumberAsync(request, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<WmsOrderImportResult>>.Success(data, data.Count));
    }

    /// <summary>
    /// Normalize edilmiş siparişi (webhook veya manuel giriş) doğrudan aktarır.
    /// </summary>
    [HttpPost("import")]
    public async Task<ActionResult<ApiResponse<WmsOrderImportResult>>> ImportAsync([FromBody] WmsImportOrderRequest request, CancellationToken cancellationToken)
    {
        var data = await _importService.ImportAsync(request.CompanyId, request.Order, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<WmsOrderImportResult>.Success(data));
    }

    /// <summary>
    /// Şirketin mağaza bazlı senkron durumlarını (kaldığı yer, son çalışma, hata) getirir.
    /// </summary>
    [HttpGet("sync-states/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<WmsSyncStateResponse>>>> GetSyncStatesAsync(Guid companyId)
    {
        var data = await _syncService.GetSyncStatesAsync(companyId);
        return Ok(ApiResponse<List<WmsSyncStateResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Mağazanın arka plan senkronunu açar/kapatır.
    /// </summary>
    [HttpPost("sync-states/{companyId:guid}/{companyExtensionId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> SetSyncEnabledAsync(Guid companyId, Guid companyExtensionId, [FromBody] UpdateWmsSyncStateRequest request)
    {
        await _syncService.SetSyncEnabledAsync(companyId, companyExtensionId, request, CurrentUserId);
        return Ok(ApiResponse<object>.NoContent("Senkron durumu güncellendi."));
    }
}
