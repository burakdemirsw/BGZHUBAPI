using Api.Common.Models;
using Api.Common;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Item;
using Wms.Application.Services;
using Wms.Domain.Entities;

namespace Api.Controllers.Wms.Views;

/// <summary>
/// Ürün ekranları: liste ve tek ürünün tüm detayı. Tablo bazlı CRUD aynı rota altındaki
/// üretilmiş <c>ItemController</c>'dadır.
/// </summary>
[WmsRecordAccessRequired(typeof(WmsItem))]
[Route("api/wms/items")]
public class WmsItemViewsController : WmsControllerBase
{
    private readonly IWmsItemService _itemService;

    public WmsItemViewsController(IWmsItemService itemService)
    {
        _itemService = itemService;
    }

    /// <summary>
    /// Ürün listesini sayfalar. Tip, aktiflik, renk ve beden filtreleri birlikte kullanılabilir;
    /// SearchTerm ürün kodu, açıklama ve barkodda arar.
    /// </summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<PagedResult<WmsItemListItem>>>> GetListAsync([FromBody] WmsItemListRequest request, CancellationToken cancellationToken)
    {
        var data = await _itemService.GetListAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WmsItemListItem>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Ürünün kart, açıklama, varyant, barkod, fiyat, öznitelik, not, depo/raf stoğu, sipariş istatistiği ve
    /// son 10 siparişini tek yanıtta getirir. Tüm siparişler için <c>POST api/wms/orders/list</c> ItemCode filtresiyle çağrılır.
    /// </summary>
    [HttpGet("{id:guid}/details")]
    public async Task<ActionResult<ApiResponse<WmsItemDetailResponse>>> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _itemService.GetDetailAsync(id, cancellationToken);
        return Ok(ApiResponse<WmsItemDetailResponse>.Success(data));
    }
}
