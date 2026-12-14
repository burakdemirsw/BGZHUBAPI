using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wms.Application.DTOs.Return;
using Wms.Application.Services;

namespace Api.Controllers.OrderTracking;

/// <summary>
/// Müşterinin sipariş sayfasındaki kampanya şeridi ve önerilen ürünler (müşteriye açık). Ayarları panel ayarlarıyla birlikte
/// kaydedilir (<c>order-tracking/panel-settings</c>).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("ORDER_TRACKING")]
[ApiController]
[Route("order-tracking")]
public class OrderTrackingPromotionController : ControllerBase
{
    public const string RateLimitPolicyName = "order-tracking-promotions";

    private readonly IWmsOrderTrackingPromotionService _promotionService;
    private readonly IOrderTrackingSiteSelectionService _siteSelectionService;
    private readonly IOrderTrackingLinkService _orderTrackingLinkService;

    public OrderTrackingPromotionController(
        IWmsOrderTrackingPromotionService promotionService,
        IOrderTrackingSiteSelectionService siteSelectionService,
        IOrderTrackingLinkService orderTrackingLinkService)
    {
        _promotionService = promotionService;
        _siteSelectionService = siteSelectionService;
        _orderTrackingLinkService = orderTrackingLinkService;
    }

    /// <summary>Siparişin sayfasında gösterilecek kampanya şeridi ve ürünler; siparişteki ürünler önerilmez.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicyName)]
    [HttpPost("promotions")]
    public async Task<ActionResult<ApiResponse<WmsOrderTrackingPromotionsResponse>>> GetAsync(
        [FromBody] OrderTrackingOrderRequest request,
        CancellationToken cancellationToken)
    {
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        var data = await _promotionService.GetForOrderAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, cancellationToken);
        return Ok(ApiResponse<WmsOrderTrackingPromotionsResponse>.Success(data));
    }

    /// <summary>Müşteriye gönderilen bağlantının sipariş sayfasında gösterilecekler.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicyName)]
    [HttpPost("link/promotions")]
    public async Task<ActionResult<ApiResponse<WmsOrderTrackingPromotionsResponse>>> GetByLinkAsync(
        [FromBody] OrderTrackingLinkTokenRequest request,
        CancellationToken cancellationToken)
    {
        var link = await _orderTrackingLinkService.ResolveAsync(request.Token, cancellationToken);
        var data = await _promotionService.GetForOrderAsync(
            link.CompanyId, link.ExtensionId, link.OrderNumber, cancellationToken);
        return Ok(ApiResponse<WmsOrderTrackingPromotionsResponse>.Success(data));
    }
}
