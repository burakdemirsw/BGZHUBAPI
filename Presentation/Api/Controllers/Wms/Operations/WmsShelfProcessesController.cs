using Api.Common;
using Api.Common.Models;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Operations;
using Wms.Application.Services;
using Wms.Domain.Exceptions;

namespace Api.Controllers.Wms.Operations;

/// <summary>
/// RAFTAKİP → Raf Takip raf fişleri (Rafa Ürün Ekle, Raftan Ürün Çıkar, sayımlar, Raf Sıfırla, transferler…): liste, başlık,
/// satır okutma ve "İşlemi Tamamla". İşlemler <see cref="WmsShelfProcessCatalog"/>'tadır; her işlemin kendi menüsü vardır
/// (<c>/wms/shelf-processes/{Slug}</c>) ve fiş uçlarının yetkisi fişin işleminin menüsünden gelir. Stok yalnız stok motorundan değişir.
/// </summary>
[CompanyAccessRequired]
[Route("api/wms/shelf-processes")]
public class WmsShelfProcessesController : WmsControllerBase
{
    private readonly IWmsShelfProcessService _service;
    private readonly IRoleMenuService _roleMenus;

    public WmsShelfProcessesController(IWmsShelfProcessService service, IRoleMenuService roleMenus)
    {
        _service = service;
        _roleMenus = roleMenus;
    }

    /// <summary>Raf işlemleri: adı, açıklaması ve ekranın hangi alanları göstereceği.</summary>
    [HttpPost("types")]
    [MenuAccessRequired(MenuUrls.WmsShelfAddToShelf, MenuUrls.WmsShelfRemoveFromShelf, MenuUrls.WmsShelfCount, MenuUrls.WmsShelfReset,
        MenuUrls.WmsShelfTransfer, MenuUrls.WmsShelfItemCount, MenuUrls.WmsShelfReturnPutAway, MenuUrls.WmsShelfStoreTransfer,
        MenuUrls.WmsShelfReturnToCenter, MenuUrls.WmsShelfStoreDispatch)]
    public ActionResult<ApiResponse<IReadOnlyList<WmsShelfProcessType>>> GetTypes([FromBody] WmsShelfProcessCompanyRequest request) =>
        Ok(ApiResponse<IReadOnlyList<WmsShelfProcessType>>.Success(WmsShelfProcessCatalog.All, WmsShelfProcessCatalog.All.Count));

    /// <summary>Fişte seçilebilen aktif depolar (mağaza deposu mu, raflı mı).</summary>
    [HttpPost("warehouses")]
    [MenuAccessRequired(MenuUrls.WmsShelfAddToShelf, MenuUrls.WmsShelfRemoveFromShelf, MenuUrls.WmsShelfCount, MenuUrls.WmsShelfReset,
        MenuUrls.WmsShelfTransfer, MenuUrls.WmsShelfItemCount, MenuUrls.WmsShelfReturnPutAway, MenuUrls.WmsShelfStoreTransfer,
        MenuUrls.WmsShelfReturnToCenter, MenuUrls.WmsShelfStoreDispatch)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WmsShelfProcessWarehouseOption>>>> GetWarehousesAsync(
        [FromBody] WmsShelfProcessCompanyRequest request, CancellationToken cancellationToken)
    {
        var data = await _service.GetWarehousesAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<WmsShelfProcessWarehouseOption>>.Success(data, data.Count));
    }

    /// <summary>İşlemin fişleri (süzgeçle, en yeni üstte).</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<WmsShelfProcessListResponse>>> GetListAsync([FromBody] WmsShelfProcessListRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureMenuAsync(request.ProcessCode);
        var data = await _service.GetListAsync(request, cancellationToken);
        return Ok(ApiResponse<WmsShelfProcessListResponse>.Success(data, data.TotalCount));
    }

    /// <summary>Fiş ve satırları.</summary>
    [HttpPost("get")]
    public async Task<ActionResult<ApiResponse<WmsShelfProcessDetail>>> GetAsync([FromBody] WmsShelfProcessGetRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureProcessMenuAsync(request.CompanyId, request.Id, cancellationToken);
        return Detail(await _service.GetAsync(request, cancellationToken));
    }

    /// <summary>Yeni fiş açar ya da başlığı kaydeder.</summary>
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<WmsShelfProcessDetail>>> SaveAsync([FromBody] WmsShelfProcessSaveRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureMenuAsync(request.ProcessCode);
        return Detail(await _service.SaveAsync(request, RequiredUserId, cancellationToken));
    }

    /// <summary>Raf + barkod + miktar okutması; stoğa hemen yazılır (sayımda tamamlanınca).</summary>
    [HttpPost("add-line")]
    public async Task<ActionResult<ApiResponse<WmsShelfProcessDetail>>> AddLineAsync([FromBody] WmsShelfProcessAddLineRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureProcessMenuAsync(request.CompanyId, request.ProcessId, cancellationToken);
        return Detail(await _service.AddLineAsync(request, RequiredUserId, cancellationToken));
    }

    /// <summary>Rafın bütün ürünleri (Raf Sıfırla; Raflar Arası Transfer'de "Rafı Taşı").</summary>
    [HttpPost("add-shelf")]
    public async Task<ActionResult<ApiResponse<WmsShelfProcessDetail>>> AddShelfAsync([FromBody] WmsShelfProcessAddShelfRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureProcessMenuAsync(request.CompanyId, request.ProcessId, cancellationToken);
        return Detail(await _service.AddShelfAsync(request, RequiredUserId, cancellationToken));
    }

    /// <summary>Satırı siler; stoğa etkisi geri alınır.</summary>
    [HttpPost("delete-line")]
    public async Task<ActionResult<ApiResponse<WmsShelfProcessDetail>>> DeleteLineAsync([FromBody] WmsShelfProcessLineRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureProcessMenuAsync(request.CompanyId, request.ProcessId, cancellationToken);
        return Detail(await _service.DeleteLineAsync(request, RequiredUserId, cancellationToken));
    }

    /// <summary>"İşlemi Tamamla": sayım stoğa eşitlenir, transfer hedef depoya geçer; fiş bundan sonra değişmez.</summary>
    [HttpPost("complete")]
    public async Task<ActionResult<ApiResponse<WmsShelfProcessDetail>>> CompleteAsync([FromBody] WmsShelfProcessCompleteRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureProcessMenuAsync(request.CompanyId, request.ProcessId, cancellationToken);
        return Detail(await _service.CompleteAsync(request, RequiredUserId, cancellationToken));
    }

    private ActionResult<ApiResponse<WmsShelfProcessDetail>> Detail(WmsShelfProcessDetail data) =>
        Ok(ApiResponse<WmsShelfProcessDetail>.Success(data, data.Lines.Count));

    /// <summary>İşlemin menüsü kullanıcının rolünde açık olmalı (MenuAccessRequired'ın işlem başına hâli).</summary>
    private async Task EnsureMenuAsync(string? processCode)
    {
        var type = WmsShelfProcessCatalog.Find(processCode) ?? throw WmsErrors.ShelfProcessUnknownCode(processCode?.Trim() ?? string.Empty);
        if (!await _roleMenus.IsUserAuthorizedMenuAsync(RequiredUserId, $"{MenuUrls.WmsShelfProcessesPrefix}/{type.Slug}"))
            throw AppErrors.MenuAccessDenied;
    }

    private async Task EnsureProcessMenuAsync(Guid companyId, Guid processId, CancellationToken cancellationToken)
    {
        var code = await _service.GetProcessCodeAsync(companyId, processId, cancellationToken) ?? throw WmsErrors.ShelfProcessNotFound;
        await EnsureMenuAsync(code);
    }
}
