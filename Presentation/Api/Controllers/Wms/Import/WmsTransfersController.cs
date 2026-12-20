using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Transfer;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Import;

/// <summary>
/// RAFTAKİP → Ayarlar: şirket ürün ve sipariş aktarımını mağaza bazında açar, kapatır ve hemen çalıştırır. Bütün uçlar ekranın
/// güncel durumunu döner.
/// </summary>
[CompanyAccessRequired]
[MenuAccessRequired(MenuUrls.WmsSettings)]
[Route("api/wms/transfers")]
public class WmsTransfersController : WmsControllerBase
{
    private readonly IWmsTransferService _service;

    public WmsTransfersController(IWmsTransferService service)
    {
        _service = service;
    }

    /// <summary>Şirketin mağazaları, aktarımlarının durumu ve aktarılan ürün / sipariş sayısı.</summary>
    [HttpPost("overview")]
    public async Task<ActionResult<ApiResponse<WmsTransferOverview>>> GetOverviewAsync([FromBody] WmsTransferOverviewRequest request, CancellationToken cancellationToken)
        => Result(await _service.GetOverviewAsync(request.CompanyId, cancellationToken));

    /// <summary>Mağazanın ürün ya da sipariş aktarımını açar / kapatır; açılınca ilk aktarım hemen sıraya girer.</summary>
    [HttpPost("store")]
    public async Task<ActionResult<ApiResponse<WmsTransferOverview>>> SetStoreAsync([FromBody] UpdateWmsStoreTransferRequest request, CancellationToken cancellationToken)
        => Result(await _service.SetStoreAsync(request, RequiredUserId, cancellationToken));

    /// <summary>Siparişi sitenin bildirimi gelince hemen almayı açar / kapatır.</summary>
    [HttpPost("order-notice")]
    public async Task<ActionResult<ApiResponse<WmsTransferOverview>>> SetOrderNoticeAsync([FromBody] UpdateWmsOrderNoticeRequest request, CancellationToken cancellationToken)
        => Result(await _service.SetOrderNoticeAsync(request, RequiredUserId, cancellationToken));

    /// <summary>Açık aktarımı beklemeden çalıştırır.</summary>
    [HttpPost("run")]
    public async Task<ActionResult<ApiResponse<WmsTransferOverview>>> RunNowAsync([FromBody] RunWmsTransferRequest request, CancellationToken cancellationToken)
        => Result(await _service.RunNowAsync(request, RequiredUserId, cancellationToken));

    private ActionResult<ApiResponse<WmsTransferOverview>> Result(WmsTransferOverview overview)
        => Ok(ApiResponse<WmsTransferOverview>.Success(overview, overview.Stores.Count));
}
