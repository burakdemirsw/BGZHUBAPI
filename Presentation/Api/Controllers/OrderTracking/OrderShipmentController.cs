using Ai.Application.Services;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Api.Controllers.Wms;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using OrderTracking.Application.DTOs.OrderShipment;
using OrderTracking.Application.Services;

namespace Api.Controllers.OrderTracking;

/// <summary>
/// Sipariş kargoları (personel ekranı): siparişi iade talebinden bağımsız olarak kargo firmasına
/// bildirir ve kargo numarasını döner; önceki gönderiler listelenir (dbo.WmsOrderShipments).
/// Tüm uçlar yetki ister (<see cref="WmsControllerBase"/>: Admin şeması); kayıt yazan uç audit
/// kullanıcısını token'dan alır.
///
/// Sipariş takip ekranının kuralı izlenir: şirket, sağlayıcı ve sipariş numarası rotada değil istek
/// modelinde taşınır; okuma uçları da <c>POST</c>'tur.
/// </summary>
[AppAccessRequired("ORDER_TRACKING")]
[CompanyAccessRequired]
[AiActionApp("Sipariş Takip & İade")]
[Route("order-tracking/order-shipments")]
public class OrderShipmentController : WmsControllerBase
{
    private readonly IWmsOrderShipmentService _orderShipmentService;

    public OrderShipmentController(IWmsOrderShipmentService orderShipmentService)
    {
        _orderShipmentService = orderShipmentService;
    }

    /// <summary>Şirketin gönderileri, en yeniden eskiye (SearchTerm: sipariş / kargo / takip numarası).</summary>
    [AiAction("order_tracking.list_shipments", AiAppActionKind.Read, "Siparişlerin kargo gönderileri, en yeniden eskiye (sipariş, kargo ya da takip numarasında arama): kargo firması, takip numarası, kapıda ödeme, durum.", MenuUrl = MenuUrls.OrderTrackingShipments)]
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<WmsOrderShipmentResponse>>>> GetPagedAsync(
        [FromBody] PaginationRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _orderShipmentService.GetPagedAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WmsOrderShipmentResponse>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Siparişi kargo firmasına bildirir: firmada gönderi açılır, sonuç kaydedilir ve kargo numarası
    /// (firmaya giden referans numarası) döner. Alıcı adresi ve kapıda ödeme siparişten okunur;
    /// siparişe birden çok gönderi açılabilir.
    /// </summary>
    [HttpPost("cargo")]
    public async Task<ActionResult<ApiResponse<WmsOrderShipmentResponse>>> CreateAsync(
        [FromBody] CreateWmsOrderShipmentRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _orderShipmentService.CreateAsync(
            request, RequiredUserId, HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);

        return Ok(ApiResponse<WmsOrderShipmentResponse>.Success(data));
    }
}
