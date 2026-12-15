using Api.Common.Models;
using Api.Common;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Order;
using Wms.Application.Services;
using Wms.Domain.Entities;

namespace Api.Controllers.Wms.Views;

/// <summary>
/// Sipariş ekranları: liste ve tek siparişin tüm detayı. Tablo bazlı CRUD aynı rota altındaki
/// üretilmiş <c>OrderController</c>'dadır (<c>paged</c>, <c>{id}</c>, <c>update</c>, <c>delete</c>).
/// </summary>
[WmsRecordAccessRequired(typeof(WmsOrder))]
[Route("api/wms/orders")]
public class WmsOrderViewsController : WmsControllerBase
{
    private readonly IWmsOrderService _orderService;

    public WmsOrderViewsController(IWmsOrderService orderService)
    {
        _orderService = orderService;
    }

    /// <summary>
    /// Sipariş listesini sayfalar. Durum, kaynak, süreç, depo, müşteri, ürün, iptal ve tarih filtreleri
    /// birlikte kullanılabilir; SearchTerm sipariş/belge/kaynak numarası, müşteri, alıcı, telefon ve kargo takip numarasında arar.
    /// </summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<PagedResult<WmsOrderListItem>>>> GetListAsync([FromBody] WmsOrderListRequest request, CancellationToken cancellationToken)
    {
        var data = await _orderService.GetListAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WmsOrderListItem>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Siparişin başlık, müşteri, teslimat/fatura adresi, satır (döviz kırılımlı), toplam, ödeme, kargo,
    /// fatura ve iade bilgilerini tek yanıtta getirir.
    /// </summary>
    [HttpGet("{id:guid}/details")]
    public async Task<ActionResult<ApiResponse<WmsOrderDetailResponse>>> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _orderService.GetDetailAsync(id, cancellationToken);
        return Ok(ApiResponse<WmsOrderDetailResponse>.Success(data));
    }
}
