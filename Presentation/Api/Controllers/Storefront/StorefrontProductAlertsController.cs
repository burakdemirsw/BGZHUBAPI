using Ai.Application.Services;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.ProductAlert;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: Web Sitesi AI Asistanı'nda bırakılan "gelince haber ver" ve "fiyatı düşünce haber ver" istekleri (Haber Bekleyenler
/// ekranı: liste, ürün özeti ve rapor; salt okunur). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontProductAlertsController(
    IStorefrontProductAlertPanelService alertService,
    IStorefrontProductAlertReportService reportService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>İstekler (yeniden eskiye) ve durum sayıları: bekliyor, SMS gitti, gönderilemedi, süresi doldu.</summary>
    [AiAction("storefront.list_product_alerts", AiAppActionKind.Read, "Ürün stoğa girince haber verilmesini isteyen müşteriler.", MenuUrl = MenuUrls.StorefrontProductAlerts)]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontProductAlertListResponse>>> GetListAsync(
        [FromBody] StorefrontProductAlertListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await alertService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontProductAlertListResponse>.Success(data));
    }

    /// <summary>Haber beklenen ürünler ve her birini bekleyen kişi sayısı, en çok beklenen önce.</summary>
    [AiAction("storefront.list_awaited_products", AiAppActionKind.Read, "Haber beklenen ürünler ve her birini bekleyen kişi sayısı.", MenuUrl = MenuUrls.StorefrontProductAlerts)]
    [HttpPost("products")]
    public async Task<ActionResult<ApiResponse<StorefrontProductAlertProductListResponse>>> GetProductsAsync(
        [FromBody] StorefrontProductAlertProductListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await alertService.GetProductsAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontProductAlertProductListResponse>.Success(data));
    }

    /// <summary>Dönemin raporu: istek, giden haber SMS'i, bekleme süresi, SMS'ten sonra gelen sipariş, en çok istenen ürünler.</summary>
    [AiAction("storefront.get_product_alert_report", AiAppActionKind.Read,
        "Haber Bekleyenler raporu: dönemde kaç kişi ürün gelince / fiyatı düşünce haber istedi, kaç haber SMS'i gitti, ortalama kaç günde haber verildi, haber SMS'inden sonra kaç sipariş ve ne kadar ciro geldi, şu an kaç kişi bekliyor, en çok istenen ürünler.",
        MenuUrl = MenuUrls.StorefrontProductAlerts,
        Guidance = "startDate / endDate yyyy-MM-dd (Türkiye günü, ikisi de dahil); boşsa son 30 gün. totals.orders / revenue haber SMS'i giden müşterinin SMS'ten sonraki orderWindowDays günde verdiği siparişlerdir (sohbette verilen ya da sitede verilip sohbetle eşleşen); sitede verilip hiçbir sohbetle eşleşmeyen sipariş görülmez, bunu söyle. averageWaitSeconds istekten SMS'e geçen ortalama süredir. statuses dönemde bırakılan isteklerin bugünkü durumudur. waitingNow ve waitingProducts dönemden bağımsız, bugün bekleyenlerdir.")]
    [HttpPost("report")]
    public async Task<ActionResult<ApiResponse<StorefrontProductAlertReportResponse>>> GetReportAsync(
        [FromBody] StorefrontProductAlertReportRequest request,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetReportAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontProductAlertReportResponse>.Success(data));
    }
}
