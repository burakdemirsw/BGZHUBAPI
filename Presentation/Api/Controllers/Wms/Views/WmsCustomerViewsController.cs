using Ai.Application.Services;
using Api.Common.Models;
using Api.Common;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Customer;
using Wms.Application.Services;
using Wms.Domain.Entities;

namespace Api.Controllers.Wms.Views;

/// <summary>
/// Müşteri ekranları: liste ve tek müşterinin tüm detayı. Tablo bazlı CRUD aynı rota altındaki
/// üretilmiş <c>CustomerController</c>'dadır.
/// </summary>
[WmsRecordAccessRequired(typeof(WmsCustomer))]
[Route("api/wms/customers")]
[AiActionApp("RAFTAKİP (WMS)")]
public class WmsCustomerViewsController : WmsControllerBase
{
    private readonly IWmsCustomerService _customerService;

    public WmsCustomerViewsController(IWmsCustomerService customerService)
    {
        _customerService = customerService;
    }

    /// <summary>
    /// Müşteri listesini sayfalar. Tip, kaynak, aktiflik ve bireysel/kurumsal filtreleri birlikte kullanılabilir;
    /// SearchTerm müşteri kodu, ad, vergi/TC no, dış müşteri kimliği, e-posta ve telefonda arar.
    /// </summary>
    [AiAction("wms.list_customers", AiAppActionKind.Read, "Depo yönetimindeki müşteriler (arama ve filtrelerle).", MenuUrl = MenuUrls.WmsCustomers)]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<PagedResult<WmsCustomerListItem>>>> GetListAsync([FromBody] WmsCustomerListRequest request, CancellationToken cancellationToken)
    {
        var data = await _customerService.GetListAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WmsCustomerListItem>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Müşterinin kart, iletişim, adres, öznitelik, sipariş istatistiği ve son 10 siparişini tek yanıtta getirir.
    /// Tüm siparişler için <c>POST api/wms/orders/list</c> müşteri filtresiyle çağrılır.
    /// </summary>
    [AiAction("wms.get_customer", AiAppActionKind.Read, "Tek müşterinin bütün ayrıntısı.", MenuUrl = MenuUrls.WmsCustomers)]
    [HttpGet("{id:guid}/details")]
    public async Task<ActionResult<ApiResponse<WmsCustomerDetailResponse>>> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _customerService.GetDetailAsync(id, cancellationToken);
        return Ok(ApiResponse<WmsCustomerDetailResponse>.Success(data));
    }
}
