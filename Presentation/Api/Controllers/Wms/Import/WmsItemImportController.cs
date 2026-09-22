using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.ItemImport;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Import;

/// <summary>
/// Website / pazaryeri ürün kartlarını WMS kataloğuna aktarma uçları. Aktarım ürün kartını, açıklamasını,
/// renk / beden / varyant (görsel) ve barkodlarını açar; stok ve fiyat aktarılmaz (stoğun kaynağı WMS'tir).
/// Sağlayıcı istekteki <c>ProviderCode</c> ile seçilir (ticimax, ikas, trendyol, boyner ...).
/// </summary>
[AllowAnonymous]
[Route("api/wms/item-import")]
public class WmsItemImportController : WmsControllerBase
{
    private readonly IWmsItemSyncService _syncService;
    private readonly IWmsItemImportService _importService;

    public WmsItemImportController(IWmsItemSyncService syncService, IWmsItemImportService importService)
    {
        _syncService = syncService;
        _importService = importService;
    }

    /// <summary>
    /// Sağlayıcıdan ürün (stok) koduna uyan ürün kartlarını çekip aktarır.
    /// </summary>
    [HttpPost("by-product-code")]
    public async Task<ActionResult<ApiResponse<WmsItemImportBatchResult>>> ImportByProductCodeAsync([FromBody] WmsImportItemByProductCodeRequest request, CancellationToken cancellationToken)
    {
        var data = await _syncService.ImportByProductCodeAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsItemImportBatchResult>.Success(data, data.Items.Count));
    }

    /// <summary>
    /// Sağlayıcıdan barkoda uyan ürün kartını çekip aktarır.
    /// </summary>
    [HttpPost("by-barcode")]
    public async Task<ActionResult<ApiResponse<WmsItemImportBatchResult>>> ImportByBarcodeAsync([FromBody] WmsImportItemByBarcodeRequest request, CancellationToken cancellationToken)
    {
        var data = await _syncService.ImportByBarcodeAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsItemImportBatchResult>.Success(data, data.Items.Count));
    }

    /// <summary>
    /// Sağlayıcıdan düzenlenme / eklenme tarih aralığındaki ürün kartlarını sayfa sayfa çekip aktarır.
    /// <c>MaxItems</c> sınırına ulaşılırsa sonuçta <c>HasMore</c> döner.
    /// </summary>
    [HttpPost("by-date-range")]
    public async Task<ActionResult<ApiResponse<WmsItemImportBatchResult>>> ImportByDateRangeAsync([FromBody] WmsImportItemsByDateRangeRequest request, CancellationToken cancellationToken)
    {
        var data = await _syncService.ImportByDateRangeAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsItemImportBatchResult>.Success(data, data.Items.Count));
    }

    /// <summary>
    /// Normalize edilmiş ürün kartını (webhook veya manuel giriş) doğrudan aktarır.
    /// </summary>
    [HttpPost("import")]
    public async Task<ActionResult<ApiResponse<WmsItemImportResult>>> ImportAsync([FromBody] WmsImportItemRequest request, CancellationToken cancellationToken)
    {
        var data = await _importService.ImportAsync(request.CompanyId, request.Item, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsItemImportResult>.Success(data));
    }
}
