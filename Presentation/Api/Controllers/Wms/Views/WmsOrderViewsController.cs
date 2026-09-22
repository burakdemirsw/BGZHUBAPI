using Api.Common.Models;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Order;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Views;

/// <summary>
/// Sipariş ekranları: liste ve tek siparişin tüm detayı. Tablo bazlı CRUD aynı rota altındaki
/// üretilmiş <c>OrderController</c>'dadır (<c>paged</c>, <c>{id}</c>, <c>update</c>, <c>delete</c>).
/// </summary>
[Route("api/wms/orders")]
public class WmsOrderViewsController : WmsControllerBase
{
    private readonly IWmsOrderQueryService _orderQueryService;

    public WmsOrderViewsController(IWmsOrderQueryService orderQueryService)
    {
        _orderQueryService = orderQueryService;
    }

    /// <summary>
    /// Sipariş listesini sayfalar. Durum, kaynak, süreç, depo, müşteri, ürün, iptal ve tarih filtreleri
    /// birlikte kullanılabilir; SearchTerm sipariş/belge/kaynak numarası, müşteri, alıcı, telefon ve kargo takip numarasında arar.
    /// </summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<PagedResult<WmsOrderListItem>>>> GetListAsync([FromBody] WmsOrderListRequest request, CancellationToken cancellationToken)
    {
        var data = await _orderQueryService.GetListAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WmsOrderListItem>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Siparişin başlık, müşteri, teslimat/fatura adresi, satır (döviz kırılımlı), toplam, ödeme, kargo,
    /// fatura ve iade bilgilerini tek yanıtta getirir.
    /// </summary>
    [HttpGet("{id:guid}/details")]
    public async Task<ActionResult<ApiResponse<WmsOrderDetailResponse>>> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _orderQueryService.GetDetailAsync(id, cancellationToken);
        return Ok(ApiResponse<WmsOrderDetailResponse>.Success(data));
    }
}
