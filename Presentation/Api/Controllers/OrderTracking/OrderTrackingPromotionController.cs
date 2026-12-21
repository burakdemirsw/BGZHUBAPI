using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;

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
    private readonly IOrderTrackingAccessService _accessService;

    public OrderTrackingPromotionController(
        IWmsOrderTrackingPromotionService promotionService,
        IOrderTrackingSiteSelectionService siteSelectionService,
        IOrderTrackingLinkService orderTrackingLinkService,
        IOrderTrackingAccessService accessService)
    {
        _promotionService = promotionService;
        _siteSelectionService = siteSelectionService;
        _orderTrackingLinkService = orderTrackingLinkService;
        _accessService = accessService;
    }

    /// <summary>
    /// Siparişin sayfasında gösterilecek kampanya şeridi ve ürünler; siparişteki ürünler önerilmez. Doğrulama anahtarı ister
    /// (öneriler siparişin içeriğine göre seçilir).
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicyName)]
    [HttpPost("promotions")]
    public async Task<ActionResult<ApiResponse<WmsOrderTrackingPromotionsResponse>>> GetAsync(
        [FromBody] OrderTrackingOrderRequest request,
        [FromHeader(Name = OrderTrackingAccessHeader.Name)] string? accessToken,
        CancellationToken cancellationToken)
    {
        _accessService.Ensure(accessToken, request.CompanyId, request.ExtensionId, request.OrderNo);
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
