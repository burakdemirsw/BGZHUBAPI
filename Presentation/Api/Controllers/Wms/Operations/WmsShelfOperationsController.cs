using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Operations;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Operations;

/// <summary>
/// Raf ve ürün sorgusu, toplu raf tanımı. Rafa ekleme / çıkarma / taşıma ve sayım raf fişleriyle yapılır
/// (<see cref="WmsShelfProcessesController"/>).
/// </summary>
[CompanyAccessRequired]
[Route("api/wms/shelf-operations")]
public class WmsShelfOperationsController : WmsControllerBase
{
    private readonly IWmsShelfOperationService _service;

    public WmsShelfOperationsController(IWmsShelfOperationService service)
    {
        _service = service;
    }

    /// <summary>Okutulan rafın bilgisi ve içindeki ürünler.</summary>
    [HttpPost("shelf")]
    [MenuAccessRequired(MenuUrls.WmsPicking, MenuUrls.WmsPickings, MenuUrls.WmsShelfAddToShelf, MenuUrls.WmsShelfRemoveFromShelf,
        MenuUrls.WmsShelfCount, MenuUrls.WmsShelfReset, MenuUrls.WmsShelfTransfer, MenuUrls.WmsShelfItemCount)]
    public async Task<ActionResult<ApiResponse<WmsShelfLookupResponse>>> GetShelfAsync([FromBody] WmsShelfLookupRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetShelfAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsShelfLookupResponse>.Success(data, data.Items.Count));
    }

    /// <summary>Okutulan ürünün depodaki yeri (raflar, rafsız stok, açık emirlerde bekleyen).</summary>
    [HttpPost("locate")]
    [MenuAccessRequired(MenuUrls.WmsPicking, MenuUrls.WmsPickings, MenuUrls.WmsShelfAddToShelf, MenuUrls.WmsShelfRemoveFromShelf,
        MenuUrls.WmsShelfCount, MenuUrls.WmsShelfReset, MenuUrls.WmsShelfTransfer, MenuUrls.WmsShelfItemCount)]
    public async Task<ActionResult<ApiResponse<WmsItemLocateResponse>>> LocateAsync([FromBody] WmsItemLocateRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.LocateItemAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsItemLocateResponse>.Success(data, data.Shelves.Count));
    }

    /// <summary>Toplu raf tanımı: olmayan raflar açılır, var olanlar atlanır.</summary>
    [HttpPost("bulk-shelves")]
    [MenuAccessRequired(MenuUrls.WmsShelves)]
    public async Task<ActionResult<ApiResponse<WmsBulkShelfResult>>> CreateShelvesAsync([FromBody] WmsBulkShelfRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.CreateShelvesAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsBulkShelfResult>.Success(data, data.CreatedCount));
    }
}
