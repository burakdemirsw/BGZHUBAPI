using Ai.Application.Services;
using System;
using System.Collections.Generic;
using System.Security.Claims;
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
/// Sipariş Takip &amp; İade'nin iade kuralları: değişim, fotoğraf, hediye çeki ve otomatik onay. Talebi açma ve sonuçlandırma
/// uçları <see cref="OrderTrackingController"/>'dadır.
///
/// Müşterinin iade formunun okuduğu uçlar <c>[AllowAnonymous]</c> ile tek tek işaretlenir; diğerleri personel işlemidir,
/// yetki ister ve kullanıcı yalnız kendi şirketinde çalışabilir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("ORDER_TRACKING")]
[AiActionApp("Sipariş Takip & İade")]
[ApiController]
[Route("order-tracking")]
public class OrderReturnPolicyController : ControllerBase
{
    private readonly IWmsReturnClaimPolicyService _policyService;
    private readonly IWmsReturnClaimResolutionService _resolutionService;
    private readonly IWmsReturnClaimExchangeService _exchangeService;
    private readonly IWmsReturnClaimGiftVoucherService _giftVoucherService;
    private readonly IOrderTrackingSiteSelectionService _siteSelectionService;
    private readonly IOrderTrackingLinkService _orderTrackingLinkService;
    private readonly IOrderTrackingAccessService _accessService;

    public OrderReturnPolicyController(
        IWmsReturnClaimPolicyService policyService,
        IWmsReturnClaimResolutionService resolutionService,
        IWmsReturnClaimExchangeService exchangeService,
        IWmsReturnClaimGiftVoucherService giftVoucherService,
        IOrderTrackingSiteSelectionService siteSelectionService,
        IOrderTrackingLinkService orderTrackingLinkService,
        IOrderTrackingAccessService accessService)
    {
        _policyService = policyService;
        _resolutionService = resolutionService;
        _exchangeService = exchangeService;
        _giftVoucherService = giftVoucherService;
        _siteSelectionService = siteSelectionService;
        _orderTrackingLinkService = orderTrackingLinkService;
        _accessService = accessService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    /// <summary>İade formunda değişim ve hediye çekinin sunulup sunulmayacağı, hangi nedende fotoğraf isteneceği.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(OrderTrackingController.PublicRateLimitPolicyName)]
    [HttpPost("return-claim/options")]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimOptionsResponse>>> GetOptionsAsync(
        [FromBody] WmsReturnClaimOptionsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _resolutionService.GetOptionsAsync(request.CompanyId, request.ExtensionId, cancellationToken);
        return Ok(ApiResponse<WmsReturnClaimOptionsResponse>.Success(data));
    }

    /// <summary>Seçilen sipariş satırlarının yerine istenebilecek beden / renkler; siteden anlık okunur. Doğrulama anahtarı ister.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(OrderTrackingController.PublicRateLimitPolicyName)]
    [HttpPost("return-claim/exchange-options")]
    public async Task<ActionResult<ApiResponse<List<WmsExchangeLineOptionsResponse>>>> GetExchangeOptionsAsync(
        [FromBody] WmsExchangeOptionsRequest request,
        [FromHeader(Name = OrderTrackingAccessHeader.Name)] string? accessToken,
        CancellationToken cancellationToken)
    {
        _accessService.Ensure(accessToken, request.CompanyId, request.ExtensionId, request.OrderNo);
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        var data = await _exchangeService.GetOptionsAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, request.LineIds, cancellationToken);
        return Ok(ApiResponse<List<WmsExchangeLineOptionsResponse>>.Success(data, data.Count));
    }

    /// <summary>Bağlantının siparişindeki satırların yerine istenebilecek beden / renkler.</summary>
    [AllowAnonymous]
    [EnableRateLimiting(OrderTrackingController.PublicRateLimitPolicyName)]
    [HttpPost("link/exchange-options")]
    public async Task<ActionResult<ApiResponse<List<WmsExchangeLineOptionsResponse>>>> GetLinkExchangeOptionsAsync(
        [FromBody] WmsExchangeOptionsByLinkRequest request,
        CancellationToken cancellationToken)
    {
        var link = await _orderTrackingLinkService.ResolveAsync(request.Token, cancellationToken);
        var data = await _exchangeService.GetOptionsAsync(
            link.CompanyId, link.ExtensionId, link.OrderNumber, request.LineIds, cancellationToken);
        return Ok(ApiResponse<List<WmsExchangeLineOptionsResponse>>.Success(data, data.Count));
    }

    /// <summary>Şirketin iade kuralları (Ayarlar ekranı). Yetki ister.</summary>
    [AiAction("order_tracking.get_return_policy", AiAppActionKind.Read, "Şirketin iade kuralları: iade / değişim seçenekleri, otomatik onay kuralları ve sonraki taleplere uygulanan diğer kurallar.", MenuUrl = MenuUrls.OrderTrackingSettings)]
    [HttpPost("return-claims/policy")]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimPolicyDto>>> GetPolicyAsync(
        [FromBody] WmsReturnClaimPolicyRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _policyService.GetAsync(CurrentUserId, request.CompanyId, cancellationToken);
        return Ok(ApiResponse<WmsReturnClaimPolicyDto>.Success(data));
    }

    /// <summary>İade kurallarının tamamını kaydeder; sonraki taleplere uygulanır. Rolünde Ayarlar menüsü olan kaydeder.</summary>
    [AiAction("order_tracking.save_return_policy", AiAppActionKind.Change, "İade kurallarının tamamını kaydeder (policy: bugünkü kuralların tamamı, yalnız istenen değişiklikle); listede olmayan otomatik onay kuralı silinir. Sonraki taleplere uygulanır.", CurrentValueAction = "order_tracking.get_return_policy")]
    [HttpPost("return-claims/policy/save")]
    [MenuAccessRequired(MenuUrls.OrderTrackingSettings)]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimPolicyDto>>> SavePolicyAsync(
        [FromBody] SaveWmsReturnClaimPolicyRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _policyService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<WmsReturnClaimPolicyDto>.Success(data));
    }

    /// <summary>Talebin fotoğrafları, yerine istenen ürünler, değişim siparişi ve hediye çeki. Yetki ister.</summary>
    [AiAction("order_tracking.get_return_claim_resolution", AiAppActionKind.Read, "Tek iade talebinin sonucu: fotoğrafları, yerine istenen ürünler, açılan değişim siparişi ve hediye çeki (talep numarasıyla).", MenuUrl = MenuUrls.OrderTrackingClaims)]
    [HttpPost("return-claims/resolution")]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimResolutionResponse>>> GetResolutionAsync(
        [FromBody] WmsReturnClaimResolutionRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _resolutionService.GetAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<WmsReturnClaimResolutionResponse>.Success(data));
    }

    /// <summary>Onaylanmış ama değişim siparişi ya da hediye çeki henüz açılmamış talepler. Yetki ister.</summary>
    [AiAction("order_tracking.list_pending_actions", AiAppActionKind.Read, "Onaylanmış ama değişim siparişi ya da hediye çeki henüz açılmamış iade talepleri.", MenuUrl = MenuUrls.OrderTrackingClaims)]
    [HttpPost("return-claims/pending-actions")]
    public async Task<ActionResult<ApiResponse<List<WmsReturnClaimPendingActionResponse>>>> GetPendingActionsAsync(
        [FromBody] WmsReturnClaimPendingActionRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _resolutionService.GetPendingActionsAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<List<WmsReturnClaimPendingActionResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Onaylanmış değişim talebinin siparişini sitede açar; <c>OrderNumber</c> doluysa mağazanın kendi açtığı siparişi talebe
    /// yazar. Yetki ister.
    /// </summary>
    [HttpPost("return-claims/exchange-order")]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimExchangeOrderResponse>>> CreateExchangeOrderAsync(
        [FromBody] WmsReturnClaimExchangeOrderRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _exchangeService.CreateOrderAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<WmsReturnClaimExchangeOrderResponse>.Success(data));
    }

    /// <summary>
    /// Onaylanmış talep için sitede hediye çeki açar ve kodunu müşteriye SMS ile gönderir; <c>Code</c> doluysa mağazanın kendi
    /// açtığı çeki talebe yazar. Yetki ister.
    /// </summary>
    [HttpPost("return-claims/gift-voucher")]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimGiftVoucherResponse>>> CreateGiftVoucherAsync(
        [FromBody] WmsReturnClaimGiftVoucherRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _giftVoucherService.CreateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<WmsReturnClaimGiftVoucherResponse>.Success(data));
    }
}
