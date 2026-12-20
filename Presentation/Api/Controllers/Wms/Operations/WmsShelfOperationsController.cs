using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Operations;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Operations;

/// <summary>
/// Raf işlemleri (okutma ekranı): raf ve ürün sorgusu, rafa yerleştirme / ekleme / çıkarma / raftan rafa, toplu raf tanımı.
/// Stok yalnız stok motorundan değişir; bu uçlar onu çağırır.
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
    [MenuAccessRequired(MenuUrls.WmsShelfOperations, MenuUrls.WmsPicking, MenuUrls.WmsPickings)]
    public async Task<ActionResult<ApiResponse<WmsShelfLookupResponse>>> GetShelfAsync([FromBody] WmsShelfLookupRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetShelfAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsShelfLookupResponse>.Success(data, data.Items.Count));
    }

    /// <summary>Okutulan ürünün depodaki yeri (raflar, rafsız stok, açık emirlerde bekleyen).</summary>
    [HttpPost("locate")]
    [MenuAccessRequired(MenuUrls.WmsShelfOperations, MenuUrls.WmsPicking, MenuUrls.WmsPickings)]
    public async Task<ActionResult<ApiResponse<WmsItemLocateResponse>>> LocateAsync([FromBody] WmsItemLocateRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.LocateItemAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsItemLocateResponse>.Success(data, data.Shelves.Count));
    }

    /// <summary>Raf işlemi: okutma stok motoruna hemen yazılır.</summary>
    [HttpPost("execute")]
    [MenuAccessRequired(MenuUrls.WmsShelfOperations)]
    public async Task<ActionResult<ApiResponse<WmsShelfOperationResult>>> ExecuteAsync([FromBody] WmsShelfOperationRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.ExecuteAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsShelfOperationResult>.Success(data));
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
