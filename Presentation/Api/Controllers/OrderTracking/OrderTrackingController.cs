using Ai.Application.Services;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using Domain.Enums;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Hosting;
using System.Collections.Generic;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;

namespace Api.Controllers.OrderTracking;

/// <summary>
/// Sipariş takip ekranı. Müşteriye açık uçlar (sipariş sorgulama, doğrulama, iade talebi açma)
/// <c>[AllowAnonymous]</c> ile tek tek işaretlenir; talebi sonuçlandırma ve iade kargosu açma/iptal
/// personel işlemidir ve varsayılan yetkiyi (Admin şeması) gerektirir. Sınıf düzeyinde
/// <c>[AllowAnonymous]</c> kullanılmaz: kullanılırsa metot üzerindeki <c>[Authorize]</c> etkisiz kalır.
///
/// Şirket, sağlayıcı, sipariş ve belge numarası rotada taşınmaz; hepsi istek modelinde gelir.
/// Bu yüzden okuma uçları da <c>POST</c>'tur ve rotalar sabit segmentlerden oluşur.
///
/// Müşteri panelinin siparişle çalışan uçları önce sitenin uygulamada kullanıldığını denetler
/// (<see cref="IOrderTrackingSiteSelectionService"/>); <c>link/*</c> uçları denetlemez, gönderilmiş bağlantı çalışır.
///
/// Siparişin bilgisini döndüren ya da siparişe iş yapan müşteri uçları (detay, iade talepleri, iade açma, iade kargosu) doğrulama
/// anahtarı ister (<see cref="OrderTrackingAccessHeader.Name"/> başlığı, <see cref="IOrderTrackingAccessService"/>): anahtar SMS
/// kodu ya da telefonla doğrulamada verilir. Sorgulama özeti (<c>order</c>), doğrulama ve şirket bazlı listeler anahtar istemez.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("ORDER_TRACKING")]
[AiActionApp("Sipariş Takip & İade")]
[ApiController]
[Route("order-tracking")]
public class OrderTrackingController : ControllerBase
{
    public const string UsageRateLimitPolicyName = "order-tracking-usage";

    /// <summary>
    /// Doğrulama: SMS kodu ve telefon numarası denemesi yapılamasın diye IP başına sınır (sipariş başına sınır serviste);
    /// iki yöntem aynı sayaçtadır.
    /// </summary>
    public const string PhoneVerifyRateLimitPolicyName = "order-tracking-phone-verify";

    /// <summary>Sipariş numarasıyla / bağlantıyla sipariş arama: numara taraması yapılamasın diye sıkı sınır.</summary>
    public const string LookupRateLimitPolicyName = "order-tracking-lookup";

    /// <summary>Doğrulama SMS'i: SMS yağdırma ve SMS masrafı için sıkı sınır (aynı siparişe tekrar gönderim aralığı serviste).</summary>
    public const string SmsCodeRateLimitPolicyName = "order-tracking-sms-code";

    /// <summary>Sayfanın öteki herkese açık uçları (marka, ayrıntı, iade talebi, seçim listeleri): geniş sınır.</summary>
    public const string PublicRateLimitPolicyName = "order-tracking-public";

    private readonly IOrderTrackingService _orderTrackingService;
    private readonly IWmsReturnCatalogService _returnCatalogService;
    private readonly IWmsOrderTrackingSettingResolver _settingResolver;
    private readonly IWmsReturnClaimService _returnClaimService;
    private readonly IWmsReturnClaimCargoService _returnClaimCargoService;
    private readonly IOrderTrackingLinkService _orderTrackingLinkService;
    private readonly IOrderTrackingSiteSelectionService _siteSelectionService;
    private readonly IOrderTrackingUsageService _usageService;
    private readonly IWmsOrderTrackingPanelSettingService _panelSettingService;
    private readonly IWmsReturnClaimReportService _returnClaimReportService;
    private readonly IWmsReturnClaimListService _returnClaimListService;
    private readonly IOrderTrackingAccessService _accessService;
    private readonly IHostEnvironment _environment;

    public OrderTrackingController(
        IOrderTrackingService orderTrackingService,
        IWmsReturnCatalogService returnCatalogService,
        IWmsOrderTrackingSettingResolver settingResolver,
        IWmsReturnClaimService returnClaimService,
        IWmsReturnClaimCargoService returnClaimCargoService,
        IOrderTrackingLinkService orderTrackingLinkService,
        IOrderTrackingSiteSelectionService siteSelectionService,
        IOrderTrackingUsageService usageService,
        IWmsOrderTrackingPanelSettingService panelSettingService,
        IWmsReturnClaimReportService returnClaimReportService,
        IWmsReturnClaimListService returnClaimListService,
        IOrderTrackingAccessService accessService,
        IHostEnvironment environment)
    {
        _orderTrackingService = orderTrackingService;
        _returnCatalogService = returnCatalogService;
        _settingResolver = settingResolver;
        _returnClaimService = returnClaimService;
        _returnClaimCargoService = returnClaimCargoService;
        _orderTrackingLinkService = orderTrackingLinkService;
        _siteSelectionService = siteSelectionService;
        _usageService = usageService;
        _panelSettingService = panelSettingService;
        _returnClaimReportService = returnClaimReportService;
        _returnClaimListService = returnClaimListService;
        _accessService = accessService;
        _environment = environment;
    }

    /// <summary>Bağlantıyı açan personel; token'da kullanıcı yoksa boş kalır.</summary>
    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>
    /// Müşteri sayfasının görünümü (marka, renk, metinler, destek bilgileri). Sipariş doğrulanmadan önce çağrılır.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("brand")]
    public async Task<ActionResult<ApiResponse<WmsOrderTrackingBrandResponse>>> GetBrandAsync(
        [FromBody] OrderTrackingBrandRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _settingResolver.ResolveAsync(request.CompanyId, cancellationToken);
        return data is null
            ? NotFound(ApiResponse<WmsOrderTrackingBrandResponse>.NotFound("Şirket bulunamadı."))
            : Ok(ApiResponse<WmsOrderTrackingBrandResponse>.Success(data));
    }

    /// <summary>
    /// Sipariş sorgulama: sorgulama tablosunda görünen alanları döner (sipariş, müşteri, tarih,
    /// durum, kargo firması, takip numarası). Ürün satırları ve tutarlar bu uçta dönmez,
    /// doğrulama sonrası detay ucundadır.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(LookupRateLimitPolicyName)]
    [HttpPost("order")]
    public async Task<ActionResult<ApiResponse<OrderTrackingSummaryResponse>>> GetOrderAsync(
        [FromBody] OrderTrackingOrderRequest request,
        CancellationToken cancellationToken)
    {
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        var data = await _orderTrackingService.GetOrderAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, cancellationToken);

        return Ok(ApiResponse<OrderTrackingSummaryResponse>.Success(data));
    }

    /// <summary>
    /// Sipariş detayı: tutarlar, teslimat adresi ve ürün satırları. Doğrulama anahtarı ister (sayfadaki yenileme).
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("order/detail")]
    public async Task<ActionResult<ApiResponse<OrderTrackingDetailResponse>>> GetOrderDetailAsync(
        [FromBody] OrderTrackingOrderRequest request,
        [FromHeader(Name = OrderTrackingAccessHeader.Name)] string? accessToken,
        CancellationToken cancellationToken)
    {
        _accessService.Ensure(accessToken, request.CompanyId, request.ExtensionId, request.OrderNo);
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        var data = await _orderTrackingService.GetOrderDetailAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, cancellationToken);

        return Ok(ApiResponse<OrderTrackingDetailResponse>.Success(data));
    }

    /// <summary>
    /// Siparişin iade taleplerine açılmış iade kargolarının hareketleri (en yeni gönderi önce).
    /// Hareket sorgusu yalnızca DHL (MNG) için vardır; başka firmada hareket listesi boştur
    /// (<c>IsTrackingSupported</c> false). Firma sorgusu hata verirse uç yine başarılı döner, ilgili
    /// gönderide <c>IsQueryFailed</c> true olur. Doğrulama anahtarı ister.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("order/return-cargo-tracking")]
    public async Task<ActionResult<ApiResponse<List<OrderTrackingCargoTrackResponse>>>> GetReturnCargoTrackingAsync(
        [FromBody] OrderTrackingOrderRequest request,
        [FromHeader(Name = OrderTrackingAccessHeader.Name)] string? accessToken,
        CancellationToken cancellationToken)
    {
        _accessService.Ensure(accessToken, request.CompanyId, request.ExtensionId, request.OrderNo);
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        var references = await _returnClaimCargoService.GetOpenCargoReferencesByOrderAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, cancellationToken);
        var data = await TrackReturnCargosAsync(request.CompanyId, references, cancellationToken);

        return Ok(ApiResponse<List<OrderTrackingCargoTrackResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Sipariş numarası için doğrulama kodu üretir; kod müşteriye SMS ile gider, yanıtta dönmez.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(SmsCodeRateLimitPolicyName)]
    [HttpPost("order/verification-code")]
    public async Task<ActionResult<ApiResponse<OrderTrackingVerificationResponse>>> SendVerificationCodeAsync(
        [FromBody] OrderTrackingOrderRequest request,
        CancellationToken cancellationToken)
    {
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        // SMS sağlayıcısı şirketin takip ekranı ayarından gelir; boşsa aktif SMS extension'ı kullanılır.
        var setting = await _settingResolver.ResolveAsync(request.CompanyId, cancellationToken);
        EnsureVerifyMethod(setting, OrderVerifyMethods.AllowsSms);
        var data = await _orderTrackingService.SendVerificationCodeAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, setting?.SmsExtensionCode, cancellationToken);

        return Ok(ApiResponse<OrderTrackingVerificationResponse>.Success(data));
    }

    /// <summary>
    /// Müşterinin girdiği kodu doğrular; doğruysa siparişin detayını (tutarlar, adres, ürünler) ve siparişin öteki uçları için
    /// erişim anahtarını döner.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PhoneVerifyRateLimitPolicyName)]
    [HttpPost("order/verify")]
    public async Task<ActionResult<ApiResponse<OrderTrackingVerifiedResponse>>> VerifyAsync(
        [FromBody] VerifyOrderTrackingRequest request,
        CancellationToken cancellationToken)
    {
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);
        EnsureVerifyMethod(await _settingResolver.ResolveAsync(request.CompanyId, cancellationToken), OrderVerifyMethods.AllowsSms);

        var order = await _orderTrackingService.VerifyAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, request.Key, cancellationToken);

        return Ok(ApiResponse<OrderTrackingVerifiedResponse>.Success(
            Verified(order, request.CompanyId, request.ExtensionId, request.OrderNo)));
    }

    /// <summary>
    /// SMS kodu yerine telefonla doğrulama: müşterinin yazdığı numara siparişteki telefonla uyuşursa siparişin detayını ve
    /// erişim anahtarını döner. SMS gönderilmez. Yanlış numaralar sipariş başına ve IP başına sınırlıdır.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PhoneVerifyRateLimitPolicyName)]
    [HttpPost("order/verify-phone")]
    public async Task<ActionResult<ApiResponse<OrderTrackingVerifiedResponse>>> VerifyByPhoneAsync(
        [FromBody] VerifyOrderTrackingPhoneRequest request,
        CancellationToken cancellationToken)
    {
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);
        EnsureVerifyMethod(await _settingResolver.ResolveAsync(request.CompanyId, cancellationToken), OrderVerifyMethods.AllowsPhone);

        var order = await _orderTrackingService.VerifyByPhoneAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, request.Phone, cancellationToken);

        return Ok(ApiResponse<OrderTrackingVerifiedResponse>.Success(
            Verified(order, request.CompanyId, request.ExtensionId, request.OrderNo)));
    }

    /// <summary>
    /// Yalnız geliştirme ortamında (yerel API): doğrulama yapmadan siparişin detayını ve erişim anahtarını döner; sayfanın
    /// localhost'taki "SMS Göndermeden Devam Et" kısayolu içindir. Canlıda (Production) 404 döner.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(LookupRateLimitPolicyName)]
    [HttpPost("order/dev-access")]
    public async Task<ActionResult<ApiResponse<OrderTrackingVerifiedResponse>>> GetDevAccessAsync(
        [FromBody] OrderTrackingOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
            return NotFound(ApiResponse<OrderTrackingVerifiedResponse>.NotFound("Bulunamadı."));

        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        var order = await _orderTrackingService.GetOrderDetailAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, cancellationToken);

        return Ok(ApiResponse<OrderTrackingVerifiedResponse>.Success(
            Verified(order, request.CompanyId, request.ExtensionId, request.OrderNo)));
    }

    /// <summary>
    /// Mağazanın kapattığı doğrulama yolu kullanılamaz (Ayarlar → Doğrulama ve Erişim → Doğrulama yöntemi); sayfa yalnız açık yolu
    /// gösterir, bu denetim doğrudan gelen isteği keser.
    /// </summary>
    private static void EnsureVerifyMethod(WmsOrderTrackingBrandResponse? setting, Func<string, bool> allows)
    {
        if (!allows(setting?.VerifyMethod ?? OrderVerifyMethods.Both))
            throw AppErrors.OrderTrackingVerifyMethodDisabled;
    }

    /// <summary>Doğrulanan siparişin detayı + erişim anahtarı; anahtar istekteki sipariş numarasına bağlanır (sayfa onu gönderir).</summary>
    private OrderTrackingVerifiedResponse Verified(
        OrderTrackingDetailResponse order, Guid companyId, Guid extensionId, string orderNo)
    {
        var access = _accessService.Issue(companyId, extensionId, orderNo);
        return new OrderTrackingVerifiedResponse(order, access.Token, access.ExpireDate);
    }

    /// <summary>
    /// Şirketin tanımladığı iade sebepleri (aktif olanlar, sıralı).
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("return-reasons")]
    public async Task<ActionResult<ApiResponse<List<WmsReturnClaimReasonOptionResponse>>>> GetReturnReasonsAsync(
        [FromBody] WmsReturnCatalogRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnCatalogService.GetReturnReasonsAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<List<WmsReturnClaimReasonOptionResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İade paketi teslim alınınca yapılacak işlem seçenekleri (para iadesi, hediye çeki, değişim).
    /// Şirketten bağımsız ortak kod tablosu olduğu için istek modeli almaz.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("after-return-actions")]
    public async Task<ActionResult<ApiResponse<List<WmsAfterReturnClaimActionOptionResponse>>>> GetAfterReturnActionsAsync(
        CancellationToken cancellationToken)
    {
        var data = await _returnCatalogService.GetAfterReturnActionsAsync(cancellationToken);
        return Ok(ApiResponse<List<WmsAfterReturnClaimActionOptionResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İade talebi açılmadan önce müşteriye gösterilecek maddeler (sıralı).
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("before-claim-instructions")]
    public async Task<ActionResult<ApiResponse<List<WmsBeforeReturnClaimInstructionResponse>>>> GetBeforeClaimInstructionsAsync(
        [FromBody] WmsReturnCatalogRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnCatalogService.GetBeforeClaimInstructionsAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<List<WmsBeforeReturnClaimInstructionResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İade paketinin gönderilebileceği kargo şirketleri (kod, ad, anlaşmalı müşteri no, hesap ünvanı).
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("cargo-companies")]
    public async Task<ActionResult<ApiResponse<List<WmsCargoCompanyResponse>>>> GetCargoCompaniesAsync(
        [FromBody] WmsReturnCatalogRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimService.GetCargoCompaniesAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<List<WmsCargoCompanyResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Siparişe iade talebi açar. Aynı sipariş için iptal edilmemiş bir talep varsa yenisi açılmaz.
    /// Yanıt: takip kodu ve paketin hangi kargoya, hangi müşteri numarasıyla, hangi tarihe kadar verileceği.
    /// Doğrulama anahtarı ister.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("return-claim")]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimResultResponse>>> CreateReturnClaimAsync(
        [FromBody] CreateWmsReturnClaimRequest request,
        [FromHeader(Name = OrderTrackingAccessHeader.Name)] string? accessToken,
        CancellationToken cancellationToken)
    {
        _accessService.Ensure(accessToken, request.CompanyId, request.ExtensionId, request.OrderNo);
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        var data = await _returnClaimService.CreateAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, request,
            HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);

        return Ok(ApiResponse<WmsReturnClaimResultResponse>.Success(data));
    }

    /// <summary>
    /// Siparişe açılmış iade taleplerini ürün satırlarıyla listeler (en yeni önce). Doğrulama anahtarı ister.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("return-claims")]
    public async Task<ActionResult<ApiResponse<List<WmsReturnClaimListResponse>>>> GetReturnClaimsAsync(
        [FromBody] OrderTrackingOrderRequest request,
        [FromHeader(Name = OrderTrackingAccessHeader.Name)] string? accessToken,
        CancellationToken cancellationToken)
    {
        _accessService.Ensure(accessToken, request.CompanyId, request.ExtensionId, request.OrderNo);
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        var data = await _returnClaimService.GetByOrderAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, cancellationToken);

        return Ok(ApiResponse<List<WmsReturnClaimListResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Siparişin iade taleplerini tüm detayıyla döner (kod açıklamaları, kargo bilgisi, ürün satırları). Doğrulama anahtarı ister.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("return-claims/detail")]
    public async Task<ActionResult<ApiResponse<List<WmsReturnClaimDetailResponse>>>> GetReturnClaimDetailsAsync(
        [FromBody] OrderTrackingOrderRequest request,
        [FromHeader(Name = OrderTrackingAccessHeader.Name)] string? accessToken,
        CancellationToken cancellationToken)
    {
        _accessService.Ensure(accessToken, request.CompanyId, request.ExtensionId, request.OrderNo);
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        var data = await _returnClaimService.GetDetailByOrderAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, cancellationToken);

        return Ok(ApiResponse<List<WmsReturnClaimDetailResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Siparişin iade taleplerine açılmış kargo gönderileri (en yeniden eskiye). Doğrulama anahtarı ister.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("return-claims/cargos")]
    public async Task<ActionResult<ApiResponse<List<WmsReturnClaimCargoResponse>>>> GetReturnClaimCargosAsync(
        [FromBody] OrderTrackingOrderRequest request,
        [FromHeader(Name = OrderTrackingAccessHeader.Name)] string? accessToken,
        CancellationToken cancellationToken)
    {
        _accessService.Ensure(accessToken, request.CompanyId, request.ExtensionId, request.OrderNo);
        await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

        var data = await _returnClaimCargoService.GetByOrderAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, cancellationToken);

        return Ok(ApiResponse<List<WmsReturnClaimCargoResponse>>.Success(data, data.Count));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // Kullanım verileri: müşterilerin sipariş takip sayfasında yaptıkları
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Müşteri sayfada bir işlem yaptı (sayfayı açtı, siparişini gördü, iade talebi açtı ...). Sayfa cevabı beklemez.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(UsageRateLimitPolicyName)]
    [HttpPost("usage")]
    public async Task<ActionResult<ApiResponse<bool>>> RecordUsageAsync(
        [FromBody] OrderTrackingUsageRequest request,
        CancellationToken cancellationToken)
    {
        await _usageService.RecordAsync(request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    /// <summary>Seçilen günlerde sayfayı kaç kişinin açtığı, siparişini gördüğü ve iade talebi açtığı. Yetki ister.</summary>
    [AiAction("order_tracking.get_usage_stats", AiAppActionKind.Read, "Müşteri sayfasının kullanımı: seçilen günlerde sayfayı kaç kişi açtı, siparişini gördü, iade talebi açtı.", MenuUrl = MenuUrls.OrderTrackingReports,
        Guidance = "startDate / endDate yyyy-MM-dd (Türkiye günü, ikisi de dahil, en fazla 366 gün); verilmezse bugünle birlikte son days gün.")]
    [HttpPost("usage/stats")]
    public async Task<ActionResult<ApiResponse<OrderTrackingUsageStatsResponse>>> GetUsageStatsAsync(
        [FromBody] OrderTrackingUsageStatsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _usageService.GetStatsAsync(CurrentUserId ?? Guid.Empty, request, cancellationToken);
        return Ok(ApiResponse<OrderTrackingUsageStatsResponse>.Success(data));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // Müşteri paneli ayarları: personel ekranı (/otp/settings)
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>Müşteri panelinin bütün ayarları. Yetki ister; kullanıcı yalnız kendi şirketini okur.</summary>
    [AiAction("order_tracking.get_settings", AiAppActionKind.Read, "Müşteri sayfasının (sipariş takip ve iade paneli) bütün ayarları: marka adı, logo, renk, destek iletişim bilgileri, doğrulama kodu ve bağlantı süreleri, iade talebi açık mı ve gün sınırı, teslimat şartı, iade SMS'leri, iade talebinde sitedeki sipariş durumu, kampanya şeridi.", MenuUrl = MenuUrls.OrderTrackingSettings)]
    [HttpPost("panel-settings")]
    public async Task<ActionResult<ApiResponse<WmsOrderTrackingPanelSettingsResponse>>> GetPanelSettingsAsync(
        [FromBody] WmsOrderTrackingPanelSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _panelSettingService.GetAsync(CurrentUserId ?? Guid.Empty, request.CompanyId, cancellationToken);
        return Ok(ApiResponse<WmsOrderTrackingPanelSettingsResponse>.Success(data));
    }

    /// <summary>
    /// Müşteri panelinin ayarlarını birlikte kaydeder; müşteri sayfasına hemen yansır. Rolünde Ayarlar menüsü olan kaydeder.
    /// </summary>
    [AiAction("order_tracking.save_settings", AiAppActionKind.Change, "Müşteri sayfasının ayarlarını birlikte kaydeder; müşteri sayfasına hemen yansır. Bugünkü hâldeki bütün alanları gönder, yalnız istenen alanı değiştir (null bırakılan liste alanlarına dokunulmaz).", CurrentValueAction = "order_tracking.get_settings")]
    [HttpPost("panel-settings/save")]
    [MenuAccessRequired(MenuUrls.OrderTrackingSettings)]
    public async Task<ActionResult<ApiResponse<WmsOrderTrackingPanelSettingsResponse>>> SavePanelSettingsAsync(
        [FromBody] SaveWmsOrderTrackingPanelSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _panelSettingService.SaveAsync(CurrentUserId ?? Guid.Empty, request, cancellationToken);
        return Ok(ApiResponse<WmsOrderTrackingPanelSettingsResponse>.Success(data));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // İade raporu: personel ekranı (/otp/reports)
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Aralıkta açılan iade taleplerinin özeti: sayılar, nedenler, en çok iade edilen ürünler ve bedenler, ortalama
    /// sonuçlanma süresi. Yetki ister; kullanıcı yalnız kendi şirketini okur.
    /// </summary>
    [AiAction("order_tracking.get_return_report", AiAppActionKind.Read, "Bir tarih aralığında açılan iade taleplerinin özeti: sayılar, iade nedenleri, en çok iade edilen ürünler ve bedenler, ortalama sonuçlanma süresi.", MenuUrl = MenuUrls.OrderTrackingReports)]
    [HttpPost("return-claims/report")]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimReportResponse>>> GetReturnClaimReportAsync(
        [FromBody] WmsReturnClaimReportRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimReportService.GetAsync(CurrentUserId ?? Guid.Empty, request, cancellationToken);
        return Ok(ApiResponse<WmsReturnClaimReportResponse>.Success(data));
    }

    /// <summary>
    /// Aralığın iade oranı. Sipariş sayısı e-ticaret sitesinden okunduğu için rapordan ayrıdır (uzun sürebilir). Yetki ister.
    /// </summary>
    [AiAction("order_tracking.get_return_rate", AiAppActionKind.Read, "Bir tarih aralığının iade oranı (iade talebi / sipariş). Sipariş sayısı siteden okunduğu için birkaç saniye sürebilir.", MenuUrl = MenuUrls.OrderTrackingReports)]
    [HttpPost("return-claims/report/rate")]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimRateResponse>>> GetReturnClaimRateAsync(
        [FromBody] WmsReturnClaimReportRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimReportService.GetRateAsync(CurrentUserId ?? Guid.Empty, request, cancellationToken);
        return Ok(ApiResponse<WmsReturnClaimRateResponse>.Success(data));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // Sipariş bağlantısı: şirketin müşteriye SMS doğrulamasız gönderdiği link
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Siparişe müşteri bağlantısı açar; <c>IsSendSms</c> true ise bağlantı siparişin telefonuna da gider.
    /// SMS gönderilemese bile bağlantı oluşur, sebebi yanıtta döner. Personel işlemi olduğu için yetki ister.
    /// </summary>
    [HttpPost("links")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<OrderTrackingLinkResultResponse>>> CreateLinkAsync(
        [FromBody] CreateOrderTrackingLinkRequest request,
        CancellationToken cancellationToken)
    {
        // SMS'teki marka adı ve sağlayıcı şirketin takip ekranı ayarından gelir.
        var setting = await _settingResolver.ResolveAsync(request.CompanyId, cancellationToken);
        var data = await _orderTrackingLinkService.CreateAsync(
            request, CurrentUserId, setting?.BrandName, setting?.SmsExtensionCode, cancellationToken);

        return Ok(ApiResponse<OrderTrackingLinkResultResponse>.Success(data));
    }

    /// <summary>Şirketin sipariş bağlantıları (en yeniden eskiye, sipariş numarasında arama). Yetki ister.</summary>
    [AiAction("order_tracking.list_links", AiAppActionKind.Read, "Müşteriye gönderilen sipariş bağlantıları, en yeniden eskiye (sipariş numarasında arama): açık mı, süresi, kaç kez açıldı, SMS gitti mi.", MenuUrl = MenuUrls.OrderTrackingLinks, HiddenFields = new[] { "url", "token" })]
    [HttpPost("links/paged")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<PagedResult<OrderTrackingLinkResponse>>>> GetLinksPagedAsync(
        [FromBody] PaginationRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _orderTrackingLinkService.GetPagedAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<OrderTrackingLinkResponse>>.Success(data));
    }

    /// <summary>Bağlantıyı kullanıma kapatır ya da yeniden açar. Yetki ister.</summary>
    [AiAction("order_tracking.set_link_status", AiAppActionKind.Change, "Sipariş bağlantısını kullanıma kapatır ya da yeniden açar (isActive).", MenuUrl = MenuUrls.OrderTrackingLinks, CurrentValueAction = "order_tracking.list_links")]
    [HttpPost("links/status")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<OrderTrackingLinkResponse>>> SetLinkStatusAsync(
        [FromBody] OrderTrackingLinkStatusRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _orderTrackingLinkService.SetActiveAsync(request, cancellationToken);
        return Ok(ApiResponse<OrderTrackingLinkResponse>.Success(data));
    }

    /// <summary>Var olan bağlantıyı siparişin telefonuna SMS ile yeniden gönderir. Yetki ister.</summary>
    [HttpPost("links/sms")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<OrderTrackingLinkResultResponse>>> SendLinkSmsAsync(
        [FromBody] OrderTrackingLinkSmsRequest request,
        CancellationToken cancellationToken)
    {
        var setting = await _settingResolver.ResolveAsync(request.CompanyId, cancellationToken);
        var data = await _orderTrackingLinkService.SendSmsAsync(
            request, setting?.BrandName, setting?.SmsExtensionCode, cancellationToken);

        return Ok(ApiResponse<OrderTrackingLinkResultResponse>.Success(data));
    }

    /// <summary>Bağlantı açılabilecek sağlayıcılar: şirkette etkin ve sipariş okuması desteklenenler. Yetki ister.</summary>
    [HttpPost("links/providers")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<List<OrderTrackingLinkProviderResponse>>>> GetLinkProvidersAsync(
        [FromBody] OrderTrackingLinkProviderRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _orderTrackingLinkService.GetProvidersAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<List<OrderTrackingLinkProviderResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Müşteri bağlantıyı açtığında: siparişin detayı ve şirket bazlı uçlar için şirket/sağlayıcı kimliği.
    /// SMS doğrulaması istenmez; sipariş yalnızca bağlantının anahtarından çözülür.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(LookupRateLimitPolicyName)]
    [HttpPost("link/order")]
    public async Task<ActionResult<ApiResponse<OrderTrackingLinkOrderResponse>>> GetLinkOrderAsync(
        [FromBody] OrderTrackingLinkTokenRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _orderTrackingLinkService.GetOrderAsync(request.Token, cancellationToken);
        return Ok(ApiResponse<OrderTrackingLinkOrderResponse>.Success(data));
    }

    /// <summary>Bağlantının siparişine açılmış iade kargolarının hareketleri (en yeni gönderi önce).</summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("link/return-cargo-tracking")]
    public async Task<ActionResult<ApiResponse<List<OrderTrackingCargoTrackResponse>>>> GetLinkReturnCargoTrackingAsync(
        [FromBody] OrderTrackingLinkTokenRequest request,
        CancellationToken cancellationToken)
    {
        var link = await _orderTrackingLinkService.ResolveAsync(request.Token, cancellationToken);
        var references = await _returnClaimCargoService.GetOpenCargoReferencesByOrderAsync(
            link.CompanyId, link.ExtensionId, link.OrderNumber, cancellationToken);
        var data = await TrackReturnCargosAsync(link.CompanyId, references, cancellationToken);

        return Ok(ApiResponse<List<OrderTrackingCargoTrackResponse>>.Success(data, data.Count));
    }

    /// <summary>Bağlantının siparişine açılmış iade talepleri, tüm detayıyla (en yeni önce).</summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("link/return-claims")]
    public async Task<ActionResult<ApiResponse<List<WmsReturnClaimDetailResponse>>>> GetLinkReturnClaimsAsync(
        [FromBody] OrderTrackingLinkTokenRequest request,
        CancellationToken cancellationToken)
    {
        var link = await _orderTrackingLinkService.ResolveAsync(request.Token, cancellationToken);
        var data = await _returnClaimService.GetDetailByOrderAsync(
            link.CompanyId, link.ExtensionId, link.OrderNumber, cancellationToken);

        return Ok(ApiResponse<List<WmsReturnClaimDetailResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Bağlantının siparişine iade talebi açar. Şirket, sağlayıcı ve sipariş numarası bağlantıdan alınır;
    /// talep gövdesindeki kimlik alanları dikkate alınmaz.
    /// </summary>
    [AllowAnonymous]
    [EnableRateLimiting(PublicRateLimitPolicyName)]
    [HttpPost("link/return-claim")]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimResultResponse>>> CreateLinkReturnClaimAsync(
        [FromBody] CreateWmsReturnClaimByLinkRequest request,
        CancellationToken cancellationToken)
    {
        var link = await _orderTrackingLinkService.ResolveAsync(request.Token, cancellationToken);
        var data = await _returnClaimService.CreateAsync(
            link.CompanyId, link.ExtensionId, link.OrderNumber, request.Claim,
            HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);

        return Ok(ApiResponse<WmsReturnClaimResultResponse>.Success(data));
    }

    /// <summary>
    /// Personel ekranının (/otp/claims) iade talepleri listesi: sayfalı, en yeni önce; arama (talep no, sipariş no, müşteri adı,
    /// kargo takip no) ve durum, iade nedeni, talep tipi, tarih aralığı, fotoğraf süzgeçleri. Satır müşterinin eklediği
    /// fotoğrafları taşır. Yetki ister; kullanıcı yalnız kendi şirketini okur.
    /// </summary>
    [HttpPost("return-claims/list")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<PagedResult<WmsReturnClaimRowResponse>>>> GetReturnClaimListAsync(
        [FromBody] WmsReturnClaimListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimListService.GetPagedAsync(CurrentUserId ?? Guid.Empty, request, cancellationToken);
        return Ok(ApiResponse<PagedResult<WmsReturnClaimRowResponse>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Şirketin iade taleplerini tüm detayıyla listeler: eski WMS'e aktarım (dış senkron) için kullanılır.
    /// Belge numarası verilirse yalnızca o belge döner ve tarih aranmaz; verilmezse tarih aralığı
    /// zorunludur (talep tarihine uygulanır, bitiş tarihi saat verilmezse gün sonuna kadar kapsanır).
    /// Personel/servis ucu olduğu için yetki ister; yalnız kendi şirketinin (Sistem Yöneticisi her şirketin)
    /// taleplerini okur.
    /// </summary>
    [CompanyAccessRequired]
    [AiAction("order_tracking.list_return_claims", AiAppActionKind.Read, "İade talepleri bütün ayrıntısıyla (ürünler, neden, durum, karar, kargo). Talep numarası verilirse yalnız o talep döner; verilmezse tarih aralığı gerekir.", MenuUrl = MenuUrls.OrderTrackingClaims, Guidance = "Tarihler talep tarihine uygulanır; aralığı kısa tut (en çok bir ay), uzun aralık çok veri döner. Tek talep soruluyorsa claimNumber ver.", HiddenFields = new[] { "iban", "ibanAccountDescription" })]
    [HttpPost("return-claims/by-company")]
    public async Task<ActionResult<ApiResponse<List<WmsReturnClaimDetailResponse>>>> GetCompanyReturnClaimsAsync(
        [FromBody] WmsCompanyReturnClaimRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimService.GetDetailByCompanyAsync(
            request.CompanyId, request.StartDate, request.EndDate, request.ClaimNumber, cancellationToken);

        return Ok(ApiResponse<List<WmsReturnClaimDetailResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İade talebini onaylar (durum: Kabul) ve müşteriye bilgilendirme SMS'i gönderir.
    /// Belge numarası şirket içinde benzersiz olduğu için sağlayıcı ve sipariş numarası istenmez.
    /// SMS metni şirket ayarındaki şablondan üretilir; gönderilemezse karar korunur ve yanıtta sebebi döner.
    /// Personel işlemi olduğu için yetki ister.
    /// </summary>
    [HttpPost("return-claims/approve")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimDecisionResponse>>> ApproveReturnClaimAsync(
        [FromBody] WmsReturnClaimDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimService.ApproveAsync(
            request.CompanyId, request.ClaimNumber, request, cancellationToken);

        return Ok(ApiResponse<WmsReturnClaimDecisionResponse>.Success(data));
    }

    /// <summary>
    /// İade talebini reddeder (durum: Red) ve müşteriye bilgilendirme SMS'i gönderir. Yetki ister.
    /// </summary>
    [HttpPost("return-claims/reject")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimDecisionResponse>>> RejectReturnClaimAsync(
        [FromBody] WmsReturnClaimDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimService.RejectAsync(
            request.CompanyId, request.ClaimNumber, request, cancellationToken);

        return Ok(ApiResponse<WmsReturnClaimDecisionResponse>.Success(data));
    }

    /// <summary>
    /// İade talebini iptal eder (durum: İptal). Açık kargo gönderisi firmada da iptal edilir; firma
    /// iptali başaramazsa talep yine iptal edilir ve sebebi yanıtta döner. İptal edilen talep aynı
    /// siparişe yeni talep açılmasını engellemez. Personel işlemi olduğu için yetki ister.
    /// </summary>
    [HttpPost("return-claims/cancel")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimCancelResponse>>> CancelReturnClaimAsync(
        [FromBody] WmsReturnClaimCancelRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimService.CancelAsync(
            request.CompanyId, request.ClaimNumber, request, cancellationToken);

        return Ok(ApiResponse<WmsReturnClaimCancelResponse>.Success(data));
    }

    /// <summary>
    /// İade talebini satırları ve kargo gönderisi kayıtlarıyla birlikte kalıcı olarak siler.
    /// Açık kargo gönderisi olan talep silinmez; önce iptal edilmelidir. Yetki ister.
    /// </summary>
    [HttpPost("return-claims/delete")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<object>>> DeleteReturnClaimAsync(
        [FromBody] WmsReturnClaimDeleteRequest request,
        CancellationToken cancellationToken)
    {
        await _returnClaimService.DeleteAsync(request.CompanyId, request.ClaimNumber, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("İade talebi silindi."));
    }

    /// <summary>
    /// Personel ekranı: iade talebine açılmış (iptal edilmemiş) iade kargosunun hareketleri. Talep
    /// numarası şirket içinde tekil olduğu için sağlayıcı ve sipariş numarası istenmez. Yetki ister.
    /// </summary>
    [AiAction("order_tracking.track_return_cargo", AiAppActionKind.Read, "İade talebinin iade kargosunun hareketleri (talep numarasıyla).", MenuUrl = MenuUrls.OrderTrackingClaims)]
    [HttpPost("return-claims/cargo-tracking")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<List<OrderTrackingCargoTrackResponse>>>> GetReturnClaimCargoTrackingAsync(
        [FromBody] WmsReturnClaimCargoTrackingRequest request,
        CancellationToken cancellationToken)
    {
        var references = await _returnClaimCargoService.GetOpenCargoReferencesByClaimAsync(
            request.CompanyId, request.ClaimNumber, cancellationToken);
        var data = await TrackReturnCargosAsync(request.CompanyId, references, cancellationToken);

        return Ok(ApiResponse<List<OrderTrackingCargoTrackResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İade talebine kargo gönderisi açar: seçilen kargo firmasında gönderi oluşturulur, sonuç
    /// iade talebine bağlanır (takip numarası talebe de işlenir). Açık gönderisi olan talebe yenisi
    /// açılmaz. Yetki ister.
    /// </summary>
    [HttpPost("return-claims/cargo")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimCargoResultResponse>>> CreateReturnClaimCargoAsync(
        [FromBody] CreateWmsReturnClaimCargoRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimCargoService.CreateAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, request.ClaimNumber, request,
            HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);

        return Ok(ApiResponse<WmsReturnClaimCargoResultResponse>.Success(data));
    }

    /// <summary>
    /// İade talebinin açık kargo gönderisini iptal eder. İptal sonrası talebe yeni gönderi açılabilir.
    /// Yetki ister.
    /// </summary>
    [HttpPost("return-claims/cargo/cancel")]
    [CompanyAccessRequired]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimCargoResponse>>> CancelReturnClaimCargoAsync(
        [FromBody] CancelWmsReturnClaimCargoRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimCargoService.CancelAsync(
            request.CompanyId, request.ExtensionId, request.OrderNo, request.ClaimNumber, cancellationToken);

        return Ok(ApiResponse<WmsReturnClaimCargoResponse>.Success(data));
    }

    /// <summary>
    /// İade gönderilerini (WMS'teki gönderi kayıtlarından gelen firma + referans) firmadan sırayla
    /// sorgular; bir gönderinin hatası diğerini kesmez.
    /// </summary>
    private async Task<List<OrderTrackingCargoTrackResponse>> TrackReturnCargosAsync(
        Guid companyId,
        List<WmsReturnClaimCargoReferenceResponse> references,
        CancellationToken cancellationToken)
    {
        var returns = new List<OrderTrackingCargoTrackResponse>(references.Count);
        foreach (var reference in references)
        {
            returns.Add(await _orderTrackingService.GetReturnCargoTrackingAsync(
                companyId,
                reference.ClaimNumber,
                reference.CargoExtensionCode,
                reference.CargoCompanyName,
                reference.ReferenceNumber,
                cancellationToken));
        }

        return returns;
    }
}
