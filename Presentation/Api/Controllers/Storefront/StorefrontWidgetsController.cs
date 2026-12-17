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
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: şirketin site chatbotu (widget) ayarı ve ürün dizini. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontWidgetsController(
    IStorefrontWidgetService widgetService,
    IStorefrontCatalogService catalogService,
    IStorefrontCouponPanelService couponService,
    IStorefrontClickService clickService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Kayıtlı widget (yoksa null) ve bağlanabilecek e-ticaret eklentileri.</summary>
    [AiAction("storefront.get_settings", AiAppActionKind.Read, "Asistanın bütün ayarları: görünüm, karşılama, davranış, sipariş / iade / kargo kuralları, bağlı site; ürün dizininin durumu.", MenuUrl = MenuUrls.StorefrontSettings, HiddenFields = new[] { "publicKey" })]
    [HttpGet]
    public async Task<ActionResult<ApiResponse<StorefrontWidgetPageResponse>>> GetAsync(CancellationToken cancellationToken)
    {
        var data = await widgetService.GetAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<StorefrontWidgetPageResponse>.Success(data));
    }

    /// <summary>Widget'ı açar ya da günceller; ilk kayıtta genel anahtar üretilir.</summary>
    [AiAction("storefront.save_settings", AiAppActionKind.Change, "Asistanın ayarlarını kaydeder; sitedeki asistana hemen yansır.", MenuUrl = MenuUrls.StorefrontSettings, CurrentValueAction = "storefront.get_settings", Guidance = "Bugünkü ayarların tamamını gönder (gönderilmeyen alan boşalır), yalnız istenen alanı değiştir. Ziyaretçinin gördüğü metinler ve kurallar değişir; değişikliği kullanıcıya açıkça söyle.", HiddenFields = new[] { "publicKey" })]
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<StorefrontWidgetResponse>>> SaveAsync(
        [FromBody] SaveStorefrontWidgetRequest request,
        CancellationToken cancellationToken)
    {
        var data = await widgetService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontWidgetResponse>.Success(data));
    }

    /// <summary>
    /// Sitenin son siparişlerinde görülen sipariş kaynakları (pazaryerleri hariç, en çok kullanılan önce). Siteden canlı
    /// okunduğu için birkaç saniye sürebilir.
    /// </summary>
    [HttpGet("order-sources")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<string>>>> GetOrderSourcesAsync(
        [FromQuery] Guid companyExtensionId,
        CancellationToken cancellationToken)
    {
        var data = await widgetService.GetOrderSourcesAsync(CurrentUserId, companyExtensionId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<string>>.Success(data));
    }

    /// <summary>
    /// İptali seçilebilen sipariş durumlarının sitedeki adları (Ticimax'te mağaza durumlara kendi adını verebilir). Siteden canlı
    /// okunduğu için birkaç saniye sürebilir; adı değiştirilemeyen sitede boş döner.
    /// </summary>
    [HttpGet("order-cancel-status-names")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StorefrontCancelStatusNameResponse>>>> GetOrderCancelStatusNamesAsync(
        [FromQuery] Guid companyExtensionId,
        CancellationToken cancellationToken)
    {
        var data = await widgetService.GetOrderCancelStatusNamesAsync(CurrentUserId, companyExtensionId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StorefrontCancelStatusNameResponse>>.Success(data));
    }

    /// <summary>
    /// Asistanın vereceği kuponun sitedeki durumu (indirimi, alt sınırı, bitişi, kalan hakkı) ve son 30 gündeki kullanımı.
    /// Siteden canlı okunur; kupon verilemiyorsa nedeni Problem alanındadır.
    /// </summary>
    [HttpPost("coupon-status")]
    public async Task<ActionResult<ApiResponse<StorefrontCouponStatusResponse>>> GetCouponStatusAsync(
        [FromBody] StorefrontCouponStatusRequest request,
        CancellationToken cancellationToken)
    {
        var data = await couponService.GetStatusAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontCouponStatusResponse>.Success(data));
    }

    /// <summary>Yeni genel anahtar üretir; sitedeki eski script çalışmaz, yeni kod siteye eklenmelidir.</summary>
    [HttpPost("regenerate-key")]
    public async Task<ActionResult<ApiResponse<StorefrontWidgetResponse>>> RegenerateKeyAsync(CancellationToken cancellationToken)
    {
        var data = await widgetService.RegenerateKeyAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<StorefrontWidgetResponse>.Success(data));
    }

    /// <summary>Seçilen günlerde sohbet düğmesine, yönlendirmelere ve ürün düğmelerine kaç kişinin, kaç kez tıkladığı.</summary>
    [AiAction("storefront.get_click_stats", AiAppActionKind.Read, "Seçilen günlerde sohbet düğmesine, yönlendirmelere ve ürün düğmelerine kaç kişinin, kaç kez tıkladığı.",
        Guidance = "startDate / endDate yyyy-MM-dd (Türkiye günü, ikisi de dahil, en fazla 366 gün); verilmezse bugünle birlikte son days gün.")]
    [HttpPost("click-stats")]
    public async Task<ActionResult<ApiResponse<StorefrontClickStatsResponse>>> GetClickStatsAsync(
        [FromBody] StorefrontClickStatsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await clickService.GetStatsAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontClickStatsResponse>.Success(data));
    }

    /// <summary>
    /// Ürün dizinini senkron sırasına alır; arka plan görevi (STOREFRONT_CATALOG_SYNC) birkaç dakika içinde çalıştırır.
    /// Durum GET cevabındaki Catalog alanından izlenir.
    /// </summary>
    [AiAction("storefront.request_catalog_sync", AiAppActionKind.Change, "Ürün dizinini siteden yeniden alma sırasına koyar; birkaç dakika içinde yenilenir.", MenuUrl = MenuUrls.StorefrontProducts)]
    [HttpPost("catalog-sync")]
    public async Task<ActionResult<ApiResponse<StorefrontCatalogStatusResponse>>> RequestCatalogSyncAsync(CancellationToken cancellationToken)
    {
        var data = await catalogService.RequestSyncAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<StorefrontCatalogStatusResponse>.Success(data));
    }
}
