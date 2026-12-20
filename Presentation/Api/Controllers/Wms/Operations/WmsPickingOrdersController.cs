using Api.Common;
using Api.Common.Models;
using Application.Services;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Operations;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Operations;

/// <summary>
/// Toplama emirleri ve toplama: toplanacak siparişler, emir açma / atama / iptal (Toplama Emirleri), toplayıcının okutması,
/// eksik bildirimi ve emri bitirme (Toplama).
/// </summary>
[CompanyAccessRequired]
[Route("api/wms/picking-orders")]
public class WmsPickingOrdersController : WmsControllerBase
{
    private readonly IWmsPickingOperationService _service;
    private readonly ICompanyAccessService _companyAccess;

    public WmsPickingOrdersController(IWmsPickingOperationService service, ICompanyAccessService companyAccess)
    {
        _service = service;
        _companyAccess = companyAccess;
    }

    /// <summary>Deponun toplanmayı bekleyen siparişleri (stoğu yetenler işaretli, acil olan önce).</summary>
    [HttpPost("pickable")]
    [MenuAccessRequired(MenuUrls.WmsPickings)]
    public async Task<ActionResult<ApiResponse<WmsPickableOrdersResponse>>> GetPickableAsync([FromBody] WmsPickableOrdersRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetPickableOrdersAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsPickableOrdersResponse>.Success(data, data.Orders.Count));
    }

    /// <summary>Seçilen siparişlerden toplama emri açar (raf önerisiyle).</summary>
    [HttpPost("create")]
    [MenuAccessRequired(MenuUrls.WmsPickings)]
    public async Task<ActionResult<ApiResponse<WmsPickingDetail>>> CreateAsync([FromBody] WmsCreatePickingRequest request, CancellationToken cancellationToken)
    {
        if (request.AssignedUserId is { } assignee)
            await _companyAccess.EnsureCanAccessUserAsync(RequiredUserId, assignee, cancellationToken);
        var data = await _service.CreateAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsPickingDetail>.Success(data));
    }

    /// <summary>Emri toplayıcıya verir (boşsa atamayı kaldırır).</summary>
    [HttpPost("assign")]
    [MenuAccessRequired(MenuUrls.WmsPickings)]
    public async Task<ActionResult<ApiResponse<WmsPickingDetail>>> AssignAsync([FromBody] WmsAssignPickingRequest request, CancellationToken cancellationToken)
    {
        if (request.UserId is { } assignee)
            await _companyAccess.EnsureCanAccessUserAsync(RequiredUserId, assignee, cancellationToken);
        var data = await _service.AssignAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsPickingDetail>.Success(data));
    }

    /// <summary>Hiç toplanmamış emri iptal eder; siparişler toplanabilir listesine döner.</summary>
    [HttpPost("cancel")]
    [MenuAccessRequired(MenuUrls.WmsPickings)]
    public async Task<ActionResult<ApiResponse<object>>> CancelAsync([FromBody] WmsPickingActionRequest request, CancellationToken cancellationToken)
    {
        await _service.CancelAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Toplama emri iptal edildi."));
    }

    /// <summary>Emir listesi (açık ya da bitmiş; "yalnız bana atananlar" seçilebilir).</summary>
    [HttpPost("list")]
    [MenuAccessRequired(MenuUrls.WmsPickings, MenuUrls.WmsPicking, MenuUrls.WmsPacking)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WmsPickingSummary>>>> GetListAsync([FromBody] WmsPickingListRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetListAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<WmsPickingSummary>>.Success(data, data.Count));
    }

    /// <summary>Emrin satırları (toplama rotası sırasıyla).</summary>
    [HttpPost("detail")]
    [MenuAccessRequired(MenuUrls.WmsPickings, MenuUrls.WmsPicking, MenuUrls.WmsPacking)]
    public async Task<ActionResult<ApiResponse<WmsPickingDetail>>> GetDetailAsync([FromBody] WmsPickingActionRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetDetailAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsPickingDetail>.Success(data, data.Lines.Count));
    }

    /// <summary>Toplama okutması: raf + ürün barkodu; ürün raftan sepete alınır.</summary>
    [HttpPost("scan")]
    [MenuAccessRequired(MenuUrls.WmsPicking, MenuUrls.WmsPickings)]
    public async Task<ActionResult<ApiResponse<WmsPickScanResult>>> ScanAsync([FromBody] WmsPickScanRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.ScanAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsPickScanResult>.Success(data));
    }

    /// <summary>Satırın kalanı rafta bulunamadı.</summary>
    [HttpPost("missing")]
    [MenuAccessRequired(MenuUrls.WmsPicking, MenuUrls.WmsPickings)]
    public async Task<ActionResult<ApiResponse<WmsPickingDetail>>> MarkMissingAsync([FromBody] WmsPickMissingRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.MarkMissingAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsPickingDetail>.Success(data));
    }

    /// <summary>Emri bitirir: bütün ürünleri toplanan siparişler "toplandı" olur.</summary>
    [HttpPost("complete")]
    [MenuAccessRequired(MenuUrls.WmsPicking, MenuUrls.WmsPickings)]
    public async Task<ActionResult<ApiResponse<WmsPickingDetail>>> CompleteAsync([FromBody] WmsPickingActionRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.CompleteAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsPickingDetail>.Success(data));
    }
}
