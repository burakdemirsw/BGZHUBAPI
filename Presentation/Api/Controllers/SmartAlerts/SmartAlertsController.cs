using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Services;

namespace Api.Controllers.SmartAlerts;

/// <summary>
/// Panel: Akıllı Uyarılar uygulaması. Şirket otomasyon kurar (konu → olay → koşullar); Ticimax'in sipariş ve ürün bildirimi
/// (webhook) gelince koşulu tutan otomasyon uyarı açar ve telefona bildirir. Şirket istekte gelmez, oturumdaki kullanıcıdan
/// okunur; başka şirketin kaydı bulunamadı döner.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("SMART_ALERTS")]
[AiActionApp("Otomasyonlar")]
[ApiController]
[Route("api/[controller]")]
public class SmartAlertsController(
    ISmartAlertSettingService settingService,
    ISmartAlertAutomationService automationService,
    ISmartAlertProductService productService,
    ISmartAlertProductGroupService productGroupService,
    ISmartAlertService alertService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Uygulamanın durumu, izlenebilecek siteler, ürün listesinin durumu ve sayılar.</summary>
    [AiAction("smart_alerts.get_settings", AiAppActionKind.Read, "Uygulama açık mı, izlenen siteler, ürün listesinin durumu ve sayılar.", MenuUrl = MenuUrls.SmartAlertSettings)]
    [HttpGet("overview")]
    public async Task<ActionResult<ApiResponse<SmartAlertOverviewResponse>>> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var data = await settingService.GetOverviewAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<SmartAlertOverviewResponse>.Success(data));
    }

    /// <summary>Uygulamayı açar / kapatır ve izlenecek siteleri seçer. Kapanınca süren uyarılar da kapanır.</summary>
    [AiAction("smart_alerts.save_settings", AiAppActionKind.Change, "Uygulamayı açar / kapatır ve izlenecek siteleri seçer (sourceIds: izlenecek sitelerin tamamı). Kapanınca süren uyarılar da kapanır.", CurrentValueAction = "smart_alerts.get_settings")]
    [HttpPost("settings/save")]
    [MenuAccessRequired(MenuUrls.SmartAlertSettings)]
    public async Task<ActionResult<ApiResponse<SmartAlertOverviewResponse>>> SaveSettingsAsync(
        [FromBody] SaveSmartAlertSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await settingService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SmartAlertOverviewResponse>.Success(data));
    }

    /// <summary>İzlenen sitelerin ürün listesini yeniden okur (ürün seçimi ve karşılaştırma için); birkaç dakika sürer.</summary>
    [AiAction("smart_alerts.sync_products", AiAppActionKind.Change, "İzlenen sitelerin ürün listesini yeniden okutur (birkaç dakika sürer); otomasyonda seçilecek ürün bulunamıyorsa kullanılır.")]
    [HttpPost("products/sync")]
    [MenuAccessRequired(MenuUrls.SmartAlertSettings)]
    public async Task<ActionResult<ApiResponse<SmartAlertOverviewResponse>>> SyncProductsAsync(CancellationToken cancellationToken)
    {
        var data = await settingService.RequestProductSyncAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<SmartAlertOverviewResponse>.Success(data));
    }

    /// <summary>Otomasyon kurarken seçilebilen konular, olaylar ve olayların koşulları.</summary>
    [AiAction("smart_alerts.get_catalog", AiAppActionKind.Read, "Otomasyon kurarken seçilebilen konular (Ürün, Sipariş, Müşteri), olaylar (triggerCode) ve olayların sınırları (values anahtarları, varsayılan / en az / en çok).", MenuUrl = MenuUrls.SmartAlerts)]
    [HttpGet("automations/catalog")]
    public ActionResult<ApiResponse<SmartAlertCatalogResponse>> GetCatalog()
        => Ok(ApiResponse<SmartAlertCatalogResponse>.Success(automationService.GetCatalog()));

    /// <summary>Şirketin otomasyonları, kurulma sırasıyla.</summary>
    [AiAction("smart_alerts.list_automations", AiAppActionKind.Read, "Şirketin kurduğu otomasyonlar: olay, açık / kapalı, sınırlar, seçili ürünler ve müşteri listesi, başlangıç / bitiş tarihi (scheduleStatus: active, upcoming = başlamadı, ended = süresi doldu), süren uyarı sayısı.", MenuUrl = MenuUrls.SmartAlerts)]
    [HttpGet("automations")]
    public async Task<ActionResult<ApiResponse<List<SmartAlertAutomationResponse>>>> GetAutomationsAsync(CancellationToken cancellationToken)
    {
        var data = await automationService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<SmartAlertAutomationResponse>>.Success(data));
    }

    /// <summary>Otomasyonu kurar ya da düzenler (kimlik varsa); düzenlemede olay değişmez.</summary>
    [AiAction("smart_alerts.save_automation", AiAppActionKind.Change, "Otomasyon kurar (id boş) ya da düzenler (id dolu; olay değişmez). Olay kodunu ve sınırları önce smart_alerts.get_catalog ile oku; ürün seçilecekse ürün kimliklerini smart_alerts.list_products ile, ürün grubu (ör. Çok Satanlar) seçilecekse grup kimliklerini (productGroupIds) smart_alerts.list_product_groups ile bul. Ürünün bütün varyasyonları için ürün kimliği productIds'e, yalnız bazı bedenleri / renkleri için varyasyon kimlikleri (smart_alerts.list_products → variants) variantIds'e yazılır. startDate ve endDate (yyyy-MM-dd, bitiş günü dahil) zorunludur; bitiş başlangıçtan en çok 30 gün sonra olabilir (sınır smart_alerts.get_catalog'daki maxScheduleDays). Kullanıcı tarih söylemediyse sor. Düzenlemede ürün, varyasyon (list_automations → products'ta variantId dolu olanlar), grup ve müşteri listesinin tamamı ve tarihler de gönderilir; gönderilmeyen ürün, varyasyon ve tarih kalkar.", CurrentValueAction = "smart_alerts.list_automations")]
    [HttpPost("automations/save")]
    [MenuAccessRequired(MenuUrls.SmartAlerts)]
    public async Task<ActionResult<ApiResponse<SmartAlertAutomationResponse>>> SaveAutomationAsync(
        [FromBody] SaveSmartAlertAutomationRequest request,
        CancellationToken cancellationToken)
    {
        var data = await automationService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SmartAlertAutomationResponse>.Success(data));
    }

    /// <summary>Otomasyonu açar / kapatır; kapanınca süren uyarıları da kapanır.</summary>
    [AiAction("smart_alerts.set_automation_enabled", AiAppActionKind.Change, "Otomasyonu açar / kapatır; kapanan otomasyonun süren uyarıları sona erer. Tarihi olmayan (eski) otomasyon açılmaz: önce smart_alerts.save_automation ile tarih verilir.", CurrentValueAction = "smart_alerts.list_automations")]
    [HttpPost("automations/set-enabled")]
    [MenuAccessRequired(MenuUrls.SmartAlerts)]
    public async Task<ActionResult<ApiResponse<SmartAlertAutomationResponse>>> SetAutomationEnabledAsync(
        [FromBody] SetSmartAlertAutomationEnabledRequest request,
        CancellationToken cancellationToken)
    {
        var data = await automationService.SetEnabledAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SmartAlertAutomationResponse>.Success(data));
    }

    /// <summary>Otomasyonu siler; geçmiş uyarılar listede kalır.</summary>
    [HttpPost("automations/delete")]
    [MenuAccessRequired(MenuUrls.SmartAlerts)]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAutomationAsync(
        [FromBody] DeleteSmartAlertAutomationRequest request,
        CancellationToken cancellationToken)
    {
        await automationService.DeleteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<object>.Success(new { }));
    }

    /// <summary>
    /// İzlenen sitelerin ürünleri; otomasyonda ve ürün grubunda elle seçilir (Otomasyonlar ya da Ürün Grupları menüsü). Ürünler
    /// sitenin ilk okumasından sonra gelir.
    /// </summary>
    [AiAction("smart_alerts.list_products", AiAppActionKind.Read, "İzlenen sitelerin ürünleri ve varyasyonları (beden / renk), ada / stok koduna / barkoda göre aranır (searchTerm); otomasyonda ve ürün grubunda seçilecek ürünün ya da varyasyonun kimliği buradan alınır.")]
    [HttpPost("products/paged")]
    [MenuAccessRequired(MenuUrls.SmartAlerts, MenuUrls.SmartAlertProductGroups)]
    public async Task<ActionResult<ApiResponse<PagedResult<SmartAlertPickerProductResponse>>>> GetProductsAsync(
        [FromBody] SmartAlertProductPagedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await productService.GetPagedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<PagedResult<SmartAlertPickerProductResponse>>.Success(data));
    }

    /// <summary>Şirketin ürün grupları (ör. "Çok Satanlar"), ada göre; ürün sayısı ve kullanan otomasyonlarla.</summary>
    [AiAction("smart_alerts.list_product_groups", AiAppActionKind.Read, "Şirketin ürün grupları (ör. Çok Satanlar): ad, ürün sayısı, grubu kullanan otomasyonlar. Otomasyonda grup seçilecekse kimliği buradan alınır.", MenuUrl = MenuUrls.SmartAlerts)]
    [HttpGet("product-groups")]
    public async Task<ActionResult<ApiResponse<SmartAlertProductGroupListResponse>>> GetProductGroupsAsync(CancellationToken cancellationToken)
    {
        var data = await productGroupService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<SmartAlertProductGroupListResponse>.Success(data));
    }

    /// <summary>Grubun ürünleri (düzenleme penceresi için).</summary>
    [AiAction("smart_alerts.get_product_group", AiAppActionKind.Read, "Ürün grubunun ürünleri (ad, stok kodu, stok) ve grubu kullanan otomasyonlar.", MenuUrl = MenuUrls.SmartAlertProductGroups)]
    [HttpGet("product-groups/{id:guid}")]
    public async Task<ActionResult<ApiResponse<SmartAlertProductGroupResponse>>> GetProductGroupAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await productGroupService.GetAsync(CurrentUserId, id, cancellationToken);
        return Ok(ApiResponse<SmartAlertProductGroupResponse>.Success(data));
    }

    /// <summary>Ürün grubunu kurar ya da düzenler (kimlik varsa); grubu kullanan otomasyonlar değişikliği hemen görür.</summary>
    [AiAction("smart_alerts.save_product_group", AiAppActionKind.Change, "Ürün grubu kurar (id boş) ya da düzenler (id dolu): ad şirkette tekil, productIds bütün varyasyonlarıyla gruptaki ürünlerin, variantIds yalnız bazı bedenleri / renkleri seçilen ürünlerin varyasyonlarının tamamı (ikisinden en az 1; düzenlemede smart_alerts.get_product_group'taki variantId dolu olanlar da gönderilir, gönderilmeyen çıkar). Kimlikleri smart_alerts.list_products ile bul. Grubu kullanan otomasyonlar değişikliği hemen görür.", CurrentValueAction = "smart_alerts.list_product_groups")]
    [HttpPost("product-groups/save")]
    [MenuAccessRequired(MenuUrls.SmartAlertProductGroups)]
    public async Task<ActionResult<ApiResponse<SmartAlertProductGroupSummaryResponse>>> SaveProductGroupAsync(
        [FromBody] SaveSmartAlertProductGroupRequest request,
        CancellationToken cancellationToken)
    {
        var data = await productGroupService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SmartAlertProductGroupSummaryResponse>.Success(data));
    }

    /// <summary>Ürün grubunu siler; otomasyonda kullanılan grup silinmez.</summary>
    [HttpPost("product-groups/delete")]
    [MenuAccessRequired(MenuUrls.SmartAlertProductGroups)]
    public async Task<ActionResult<ApiResponse<object>>> DeleteProductGroupAsync(
        [FromBody] DeleteSmartAlertProductGroupRequest request,
        CancellationToken cancellationToken)
    {
        await productGroupService.DeleteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<object>.Success(new { }));
    }

    /// <summary>Uyarıların sayfası: sürenler önce, sonra yeniden eskiye.</summary>
    [AiAction("smart_alerts.list_alerts", AiAppActionKind.Read, "Gerçekleşen uyarılar: önce sürenler, sonra yeniden eskiye; otomasyona, duruma ve tarihe göre süzülür.", MenuUrl = MenuUrls.SmartAlerts)]
    [HttpPost("alerts/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<SmartAlertResponse>>>> GetAlertsAsync(
        [FromBody] SmartAlertPagedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await alertService.GetPagedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<PagedResult<SmartAlertResponse>>.Success(data));
    }

    /// <summary>Süren uyarıyı kapatır; durum düzelip yeniden bozulana kadar tekrar bildirilmez.</summary>
    [AiAction("smart_alerts.dismiss_alert", AiAppActionKind.Change, "Süren uyarıyı kapatır; durum düzelip yeniden bozulana kadar tekrar bildirilmez.", MenuUrl = MenuUrls.SmartAlerts)]
    [HttpPost("alerts/dismiss")]
    public async Task<ActionResult<ApiResponse<SmartAlertResponse>>> DismissAlertAsync(
        [FromBody] DismissSmartAlertRequest request,
        CancellationToken cancellationToken)
    {
        var data = await alertService.DismissAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SmartAlertResponse>.Success(data));
    }
}
