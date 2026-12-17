using Ai.Application.Services;
using Api.Common.Models;
using Api.Common;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.CurrAcc;
using Wms.Application.Services;
using Wms.Domain.Entities;

namespace Api.Controllers.Wms.Views;

/// <summary>
/// Cari hesap ekranları (müşteri, tedarikçi, mağaza...): liste ve tek carinin tüm detayı. Tablo bazlı CRUD aynı rota altındaki
/// üretilmiş <c>CurrAccController</c>'dadır.
/// </summary>
[WmsRecordAccessRequired(typeof(WmsCurrAcc))]
[Route("api/wms/curr-acc")]
[AiActionApp("RAFTAKİP (WMS)")]
public class WmsCurrAccViewsController : WmsControllerBase
{
    private readonly IWmsCurrAccService _currAccService;

    public WmsCurrAccViewsController(IWmsCurrAccService currAccService)
    {
        _currAccService = currAccService;
    }

    /// <summary>
    /// Cari hesap listesini sayfalar. Tip, kaynak, aktiflik ve bireysel/kurumsal filtreleri birlikte kullanılabilir;
    /// SearchTerm cari kodu, ad, vergi/TC no, dış sistemdeki kimlik, e-posta ve telefonda arar.
    /// </summary>
    [AiAction("wms.list_curr_accs", AiAppActionKind.Read, "Depo yönetimindeki cari hesaplar: müşteri, tedarikçi, mağaza... (arama ve filtrelerle).", MenuUrl = MenuUrls.WmsCurrAcc)]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<PagedResult<WmsCurrAccListItem>>>> GetListAsync([FromBody] WmsCurrAccListRequest request, CancellationToken cancellationToken)
    {
        var data = await _currAccService.GetListAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WmsCurrAccListItem>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Carinin kart, iletişim, adres, öznitelik, sipariş istatistiği ve son 10 siparişini tek yanıtta getirir.
    /// Tüm siparişler için <c>POST api/wms/orders/list</c> cari filtresiyle çağrılır.
    /// </summary>
    [AiAction("wms.get_curr_acc", AiAppActionKind.Read, "Tek cari hesabın bütün ayrıntısı.", MenuUrl = MenuUrls.WmsCurrAcc)]
    [HttpGet("{id:guid}/details")]
    public async Task<ActionResult<ApiResponse<WmsCurrAccDetailResponse>>> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _currAccService.GetDetailAsync(id, cancellationToken);
        return Ok(ApiResponse<WmsCurrAccDetailResponse>.Success(data));
    }
}
