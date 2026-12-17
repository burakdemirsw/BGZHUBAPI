using Ai.Application.Services;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Report;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: Web Sitesi AI Asistanı → Raporlar. AI / temsilci payı, yanıt süreleri, mesai dışı mesajlar, saatlik ve günlük
/// trafik, asistanın üstlendiği iş. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontReportsController(IStorefrontReportService reportService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Dönemin özeti; tarih verilmezse son 30 gün.</summary>
    [AiAction("storefront.get_report", AiAppActionKind.Read,
        "Asistanın raporu: sohbetlerin yüzde kaçını AI tek başına çözdü, temsilci kaç sohbete girdi, ortalama yanıt süresi, mesai dışında cevaplanan mesajlar, saatlik / günlük trafik, kazanılan zaman, kaç çalışanlık iş, maliyet kazancı, sohbetten gelen satış (direkt ve dolaylı katkı, ciro) ve sepette bekleyenler.",
        MenuUrl = MenuUrls.StorefrontReports,
        Guidance = "startDate / endDate yyyy-MM-dd (Türkiye günü, ikisi de dahil); boşsa son 30 gün. Kazanç, Hesap Varsayımları'ndaki (storefront.get_report_settings) süre ve maliyete göre tahmindir; bunu söyle. sales.totalRevenue iki parçadır: sales.direct direkt katkı (sales.inChat sohbette verilen sipariş + sales.fromCart ürünü sohbette sepete ekleyip siparişi sitede veren), sales.indirect dolaylı katkı (sohbette konuştuğu ürünü sepete eklemeden sonra sitede alan). sales.onSite sitede verilenlerin toplamıdır (fromCart + indirect), ayrıca toplama. sales.probable olası satıştır (telefon ya da üyelik aynı, ama başka ürün aldı), ciroya katılmaz; ayrı söyle. sales.inCart sepette bekleyendir (ürünü sohbette sepete ekledi, henüz sipariş vermedi): carts sepet sayısı, amount ürünlerin tutarı (kargo hariç); satış değildir, ciroya katma.")]
    [HttpPost("summary")]
    public async Task<ActionResult<ApiResponse<StorefrontReportResponse>>> GetReportAsync(
        [FromBody] StorefrontReportRequest request,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetReportAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontReportResponse>.Success(data));
    }

    /// <summary>
    /// Sohbetten gelen satışı oluşturan siparişler (en yeni önce): direkt katkı, dolaylı katkı, olası, sayılmayan (iptal / iade) ve
    /// siparişe dönmeyip sepette bekleyenler. Dönem özetteki gibidir.
    /// </summary>
    [AiAction("storefront.list_report_sales_orders", AiAppActionKind.Read,
        "Rapordaki sohbetten gelen satışı oluşturan siparişler (sipariş no, müşteri, tutar, durum ve siparişin sohbete neden sayıldığı) ve ürünü sohbette sepete ekleyip sipariş vermeyen müşteriler.",
        MenuUrl = MenuUrls.StorefrontReports,
        Guidance = "Dönem storefront.get_report ile aynı verilir. group: direkt katkı inChat (sohbette verilen) ve fromCart (ürünü sohbette sepete ekledi, siparişi sitede verdi), dolaylı katkı indirect (sohbette konuştu, sepete eklemeden sitede aldı); üçü ciroya girer. probable olası satış (ciroya katılmaz), cancelled iptal / iade (sayılmaz), inCart sepette bekleyen: ürünü sohbette sepete ekledi, sipariş vermedi (ciroya katılmaz; productSummary ürünler, orderDate sepetin son değiştiği an, cartStage kaldığı adım: cart sepette, info bilgilerini girdi, confirm onayda bıraktı, payment sitede ödemeye geçti). matchType: product telefon ya da üyelik aynı ve sohbette konuşulan ürün alındı, site müşterinin tarayıcısı bildirdi, phone / member yalnız telefon / üyelik aynı.")]
    [MenuAccessRequired(MenuUrls.StorefrontReports)]
    [HttpPost("sales-orders")]
    public async Task<ActionResult<ApiResponse<StorefrontReportSalesOrdersResponse>>> GetSalesOrdersAsync(
        [FromBody] StorefrontReportRequest request,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetSalesOrdersAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontReportSalesOrdersResponse>.Success(data));
    }

    /// <summary>Kazanç hesabının varsayımları; kayıt yoksa varsayılanlar (isDefault).</summary>
    [AiAction("storefront.get_report_settings", AiAppActionKind.Read,
        "Raporun kazanç hesabının varsayımları: AI'ın bir cevabı temsilcinin kaç dakikasına bedel, aylık çalışma saati, saatlik maliyet.",
        MenuUrl = MenuUrls.StorefrontReports)]
    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<StorefrontReportSettingsResponse>>> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var data = await reportService.GetSettingsAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<StorefrontReportSettingsResponse>.Success(data));
    }

    /// <summary>Kazanç hesabının varsayımlarını kaydeder; yalnız raporun hesabını değiştirir.</summary>
    [AiAction("storefront.save_report_settings", AiAppActionKind.Change,
        "Raporun kazanç hesabının varsayımlarını kaydeder (bir cevabın dakikası, aylık çalışma saati, saatlik maliyet).",
        MenuUrl = MenuUrls.StorefrontReports,
        CurrentValueAction = "storefront.get_report_settings",
        Guidance = "Üç alanı birlikte gönder; değişmeyeni bugünkü değeriyle yaz. hourlyCost TL'dir, boş ya da 0 maliyet kazancını kapatır.")]
    [MenuAccessRequired(MenuUrls.StorefrontReports)]
    [HttpPost("settings/save")]
    public async Task<ActionResult<ApiResponse<StorefrontReportSettingsResponse>>> SaveSettingsAsync(
        [FromBody] StorefrontReportSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await reportService.SaveSettingsAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontReportSettingsResponse>.Success(data));
    }
}
