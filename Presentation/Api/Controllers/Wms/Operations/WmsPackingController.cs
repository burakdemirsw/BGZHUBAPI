using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Operations;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Operations;

/// <summary>
/// Paketleme masası: toplanmış emir (numarası ya da sepeti) açılır, okutulan ürün ona ihtiyacı olan siparişe yazılır; tamamlanan
/// sipariş paketlendi olur ve depo stoğundan düşer.
/// </summary>
[CompanyAccessRequired]
[MenuAccessRequired(MenuUrls.WmsPacking)]
[Route("api/wms/packing")]
public class WmsPackingController : WmsControllerBase
{
    private readonly IWmsPackingService _service;

    public WmsPackingController(IWmsPackingService service)
    {
        _service = service;
    }

    /// <summary>Toplanmış emri paketlemeye açar.</summary>
    [HttpPost("open")]
    public async Task<ActionResult<ApiResponse<WmsPackingSession>>> OpenAsync([FromBody] WmsPackingOpenRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.OpenAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsPackingSession>.Success(data, data.Orders.Count));
    }

    /// <summary>Paketleme okutması.</summary>
    [HttpPost("scan")]
    public async Task<ActionResult<ApiResponse<WmsPackScanResult>>> ScanAsync([FromBody] WmsPackScanRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.ScanAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsPackScanResult>.Success(data));
    }
}
