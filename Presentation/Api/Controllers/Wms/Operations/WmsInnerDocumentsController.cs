using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Operations;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Operations;

/// <summary>
/// Depo İşlemleri: Stok Ekle, Stok Çıkart ve Depolar Arası Transfer fişleri (iç fiş). Her türün kendi menüsü ve uçları vardır;
/// tür uçtan gelir, istekteki tür yok sayılır. Fiş kaydedilince stoğa hemen yazılır (stok motoru).
/// </summary>
[CompanyAccessRequired]
[Route("api/wms/inner-documents")]
public class WmsInnerDocumentsController : WmsControllerBase
{
    private readonly IWmsInnerDocumentService _service;

    public WmsInnerDocumentsController(IWmsInnerDocumentService service)
    {
        _service = service;
    }

    // ── Ortak: depolar, işlem tipleri ve ürün arama ──

    /// <summary>Fişte seçilebilecek aktif depolar (raf kullanıp kullanmadığıyla).</summary>
    [HttpPost("warehouses")]
    [MenuAccessRequired(MenuUrls.WmsStockIn, MenuUrls.WmsStockOut, MenuUrls.WmsWarehouseTransfers)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WmsInnerWarehouseOption>>>> GetWarehousesAsync([FromBody] WmsInnerWarehousesRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _service.GetWarehousesAsync(request, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<WmsInnerWarehouseOption>>.Success(data, data.Count));
    }

    /// <summary>Fiş türünde seçilebilecek işlem tipleri (Sayım Fazlası Girişi, Hurdaya Ayrılma, Depolar Arası Transfer…).</summary>
    [HttpPost("processes")]
    [MenuAccessRequired(MenuUrls.WmsStockIn, MenuUrls.WmsStockOut, MenuUrls.WmsWarehouseTransfers)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WmsInnerProcessOption>>>> GetProcessesAsync([FromBody] WmsInnerProcessesRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _service.GetProcessesAsync(request, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<WmsInnerProcessOption>>.Success(data, data.Count));
    }

    /// <summary>Fişe eklenecek ürün: barkod, ürün kodu (bütün varyantları) ya da koddan / addan arama; depodaki stoğuyla.</summary>
    [HttpPost("find-item")]
    [MenuAccessRequired(MenuUrls.WmsStockIn, MenuUrls.WmsStockOut, MenuUrls.WmsWarehouseTransfers)]
    public async Task<ActionResult<ApiResponse<WmsInnerItemFindResponse>>> FindItemAsync([FromBody] WmsInnerItemFindRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _service.FindItemAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsInnerItemFindResponse>.Success(data));
    }

    // ── Stok Ekle (depoya giriş) ──

    [HttpPost("stock-in/list")]
    [MenuAccessRequired(MenuUrls.WmsStockIn)]
    public Task<ActionResult<ApiResponse<IReadOnlyList<WmsInnerDocumentSummary>>>> ListStockInAsync([FromBody] WmsInnerDocumentListRequest request,
        CancellationToken cancellationToken) => ListAsync(request with { TransType = WmsInnerTransType.In }, cancellationToken);

    [HttpPost("stock-in/detail")]
    [MenuAccessRequired(MenuUrls.WmsStockIn)]
    public Task<ActionResult<ApiResponse<WmsInnerDocumentDetail>>> DetailStockInAsync([FromBody] WmsInnerDocumentActionRequest request,
        CancellationToken cancellationToken) => DetailAsync(request with { TransType = WmsInnerTransType.In }, cancellationToken);

    [HttpPost("stock-in/create")]
    [MenuAccessRequired(MenuUrls.WmsStockIn)]
    public Task<ActionResult<ApiResponse<WmsInnerDocumentDetail>>> CreateStockInAsync([FromBody] WmsInnerDocumentCreateRequest request,
        CancellationToken cancellationToken) => CreateAsync(request with { TransType = WmsInnerTransType.In }, cancellationToken);

    // ── Stok Çıkart (depodan çıkış) ──

    [HttpPost("stock-out/list")]
    [MenuAccessRequired(MenuUrls.WmsStockOut)]
    public Task<ActionResult<ApiResponse<IReadOnlyList<WmsInnerDocumentSummary>>>> ListStockOutAsync([FromBody] WmsInnerDocumentListRequest request,
        CancellationToken cancellationToken) => ListAsync(request with { TransType = WmsInnerTransType.Out }, cancellationToken);

    [HttpPost("stock-out/detail")]
    [MenuAccessRequired(MenuUrls.WmsStockOut)]
    public Task<ActionResult<ApiResponse<WmsInnerDocumentDetail>>> DetailStockOutAsync([FromBody] WmsInnerDocumentActionRequest request,
        CancellationToken cancellationToken) => DetailAsync(request with { TransType = WmsInnerTransType.Out }, cancellationToken);

    [HttpPost("stock-out/create")]
    [MenuAccessRequired(MenuUrls.WmsStockOut)]
    public Task<ActionResult<ApiResponse<WmsInnerDocumentDetail>>> CreateStockOutAsync([FromBody] WmsInnerDocumentCreateRequest request,
        CancellationToken cancellationToken) => CreateAsync(request with { TransType = WmsInnerTransType.Out }, cancellationToken);

    // ── Depolar Arası Transfer ──

    [HttpPost("transfers/list")]
    [MenuAccessRequired(MenuUrls.WmsWarehouseTransfers)]
    public Task<ActionResult<ApiResponse<IReadOnlyList<WmsInnerDocumentSummary>>>> ListTransfersAsync([FromBody] WmsInnerDocumentListRequest request,
        CancellationToken cancellationToken) => ListAsync(request with { TransType = WmsInnerTransType.Transfer }, cancellationToken);

    [HttpPost("transfers/detail")]
    [MenuAccessRequired(MenuUrls.WmsWarehouseTransfers)]
    public Task<ActionResult<ApiResponse<WmsInnerDocumentDetail>>> DetailTransferAsync([FromBody] WmsInnerDocumentActionRequest request,
        CancellationToken cancellationToken) => DetailAsync(request with { TransType = WmsInnerTransType.Transfer }, cancellationToken);

    [HttpPost("transfers/create")]
    [MenuAccessRequired(MenuUrls.WmsWarehouseTransfers)]
    public Task<ActionResult<ApiResponse<WmsInnerDocumentDetail>>> CreateTransferAsync([FromBody] WmsInnerDocumentCreateRequest request,
        CancellationToken cancellationToken) => CreateAsync(request with { TransType = WmsInnerTransType.Transfer }, cancellationToken);

    // ── Ortak gövdeler ──

    private async Task<ActionResult<ApiResponse<IReadOnlyList<WmsInnerDocumentSummary>>>> ListAsync(WmsInnerDocumentListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _service.GetListAsync(request, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<WmsInnerDocumentSummary>>.Success(data, data.Count));
    }

    private async Task<ActionResult<ApiResponse<WmsInnerDocumentDetail>>> DetailAsync(WmsInnerDocumentActionRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _service.GetDetailAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsInnerDocumentDetail>.Success(data, data.Lines.Count));
    }

    private async Task<ActionResult<ApiResponse<WmsInnerDocumentDetail>>> CreateAsync(WmsInnerDocumentCreateRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _service.CreateAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<WmsInnerDocumentDetail>.Success(data, data.Lines.Count));
    }
}
