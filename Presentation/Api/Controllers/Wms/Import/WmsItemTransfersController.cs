using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.ItemTransfer;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Import;

/// <summary>
/// RAFTAKİP → Ürünler → Ürün Aktarımları: siteden gelen ürünlerin son aktarımı (aktarıldı / uyarıyla aktarıldı / aktarılamadı ve
/// nedeni) ve aktarım servisinin mağaza başına çalışmaları. Yalnız okur; aktarımı açıp kapatmak RAFTAKİP → Ayarlar'dadır.
/// </summary>
[CompanyAccessRequired]
[MenuAccessRequired(MenuUrls.WmsItemTransfers)]
[Route("api/wms/item-transfers")]
public class WmsItemTransfersController(IWmsItemTransferService service) : WmsControllerBase
{
    /// <summary>Ürün kartı aktarılabilen siteler ve aktarımlarının son durumu.</summary>
    [HttpPost("summary")]
    public async Task<ActionResult<ApiResponse<WmsItemTransferSummary>>> GetSummaryAsync([FromBody] WmsItemTransferSummaryRequest request, CancellationToken cancellationToken)
    {
        var data = await service.GetSummaryAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsItemTransferSummary>.Success(data, data.Stores.Count));
    }

    /// <summary>Ürünlerin son aktarımı; mağaza, durum, tarih ve metinle süzülür. Durum sayıları durum süzgecinden önce sayılır.</summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<WmsItemTransferPage>>> GetPagedAsync([FromBody] WmsItemTransferQuery query, CancellationToken cancellationToken)
    {
        var data = await service.GetPagedAsync(query, cancellationToken);
        return Ok(ApiResponse<WmsItemTransferPage>.Success(data, data.TotalCount));
    }

    /// <summary>Aktarım servisinin ürün okunan çalışmaları (son 90 gün).</summary>
    [HttpPost("runs/paged")]
    public async Task<ActionResult<ApiResponse<WmsItemTransferRunPage>>> GetRunsAsync([FromBody] WmsItemTransferRunQuery query, CancellationToken cancellationToken)
    {
        var data = await service.GetRunsAsync(query, cancellationToken);
        return Ok(ApiResponse<WmsItemTransferRunPage>.Success(data, data.TotalCount));
    }
}
