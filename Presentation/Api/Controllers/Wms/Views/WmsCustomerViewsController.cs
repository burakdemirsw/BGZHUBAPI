using Api.Common.Models;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Customer;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Views;

/// <summary>
/// Müşteri ekranları: liste ve tek müşterinin tüm detayı. Tablo bazlı CRUD aynı rota altındaki
/// üretilmiş <c>CustomerController</c>'dadır.
/// </summary>
[Route("api/wms/customers")]
public class WmsCustomerViewsController : WmsControllerBase
{
    private readonly IWmsCustomerQueryService _customerQueryService;

    public WmsCustomerViewsController(IWmsCustomerQueryService customerQueryService)
    {
        _customerQueryService = customerQueryService;
    }

    /// <summary>
    /// Müşteri listesini sayfalar. Tip, kaynak, aktiflik ve bireysel/kurumsal filtreleri birlikte kullanılabilir;
    /// SearchTerm müşteri kodu, ad, vergi/TC no, dış müşteri kimliği, e-posta ve telefonda arar.
    /// </summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<PagedResult<WmsCustomerListItem>>>> GetListAsync([FromBody] WmsCustomerListRequest request, CancellationToken cancellationToken)
    {
        var data = await _customerQueryService.GetListAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WmsCustomerListItem>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Müşterinin kart, iletişim, adres, öznitelik, sipariş istatistiği ve son 10 siparişini tek yanıtta getirir.
    /// Tüm siparişler için <c>POST api/wms/orders/list</c> müşteri filtresiyle çağrılır.
    /// </summary>
    [HttpGet("{id:guid}/details")]
    public async Task<ActionResult<ApiResponse<WmsCustomerDetailResponse>>> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _customerQueryService.GetDetailAsync(id, cancellationToken);
        return Ok(ApiResponse<WmsCustomerDetailResponse>.Success(data));
    }
}
