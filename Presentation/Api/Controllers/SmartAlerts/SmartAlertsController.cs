using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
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
[ApiController]
[Route("api/[controller]")]
public class SmartAlertsController(
    ISmartAlertSettingService settingService,
    ISmartAlertAutomationService automationService,
    ISmartAlertProductService productService,
    ISmartAlertService alertService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Uygulamanın durumu, izlenebilecek siteler, ürün listesinin durumu ve sayılar.</summary>
    [HttpGet("overview")]
    public async Task<ActionResult<ApiResponse<SmartAlertOverviewResponse>>> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var data = await settingService.GetOverviewAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<SmartAlertOverviewResponse>.Success(data));
    }

    /// <summary>Uygulamayı açar / kapatır ve izlenecek siteleri seçer. Kapanınca süren uyarılar da kapanır.</summary>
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
    [HttpPost("products/sync")]
    [MenuAccessRequired(MenuUrls.SmartAlertSettings)]
    public async Task<ActionResult<ApiResponse<SmartAlertOverviewResponse>>> SyncProductsAsync(CancellationToken cancellationToken)
    {
        var data = await settingService.RequestProductSyncAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<SmartAlertOverviewResponse>.Success(data));
    }

    /// <summary>Otomasyon kurarken seçilebilen konular, olaylar ve olayların koşulları.</summary>
    [HttpGet("automations/catalog")]
    public ActionResult<ApiResponse<SmartAlertCatalogResponse>> GetCatalog()
        => Ok(ApiResponse<SmartAlertCatalogResponse>.Success(automationService.GetCatalog()));

    /// <summary>Şirketin otomasyonları, kurulma sırasıyla.</summary>
    [HttpGet("automations")]
    public async Task<ActionResult<ApiResponse<List<SmartAlertAutomationResponse>>>> GetAutomationsAsync(CancellationToken cancellationToken)
    {
        var data = await automationService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<SmartAlertAutomationResponse>>.Success(data));
    }

    /// <summary>Otomasyonu kurar ya da düzenler (kimlik varsa); düzenlemede olay değişmez.</summary>
    [HttpPost("automations/save")]
    [MenuAccessRequired(MenuUrls.SmartAlertSettings)]
    public async Task<ActionResult<ApiResponse<SmartAlertAutomationResponse>>> SaveAutomationAsync(
        [FromBody] SaveSmartAlertAutomationRequest request,
        CancellationToken cancellationToken)
    {
        var data = await automationService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SmartAlertAutomationResponse>.Success(data));
    }

    /// <summary>Otomasyonu açar / kapatır; kapanınca süren uyarıları da kapanır.</summary>
    [HttpPost("automations/set-enabled")]
    [MenuAccessRequired(MenuUrls.SmartAlertSettings)]
    public async Task<ActionResult<ApiResponse<SmartAlertAutomationResponse>>> SetAutomationEnabledAsync(
        [FromBody] SetSmartAlertAutomationEnabledRequest request,
        CancellationToken cancellationToken)
    {
        var data = await automationService.SetEnabledAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SmartAlertAutomationResponse>.Success(data));
    }

    /// <summary>Otomasyonu siler; geçmiş uyarılar listede kalır.</summary>
    [HttpPost("automations/delete")]
    [MenuAccessRequired(MenuUrls.SmartAlertSettings)]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAutomationAsync(
        [FromBody] DeleteSmartAlertAutomationRequest request,
        CancellationToken cancellationToken)
    {
        await automationService.DeleteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<object>.Success(new { }));
    }

    /// <summary>İzlenen sitelerin ürünleri; otomasyonda elle seçilir. Ürünler sitenin ilk okumasından sonra gelir.</summary>
    [HttpPost("products/paged")]
    [MenuAccessRequired(MenuUrls.SmartAlertSettings)]
    public async Task<ActionResult<ApiResponse<PagedResult<SmartAlertProductResponse>>>> GetProductsAsync(
        [FromBody] SmartAlertProductPagedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await productService.GetPagedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<PagedResult<SmartAlertProductResponse>>.Success(data));
    }

    /// <summary>Uyarıların sayfası: sürenler önce, sonra yeniden eskiye.</summary>
    [HttpPost("alerts/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<SmartAlertResponse>>>> GetAlertsAsync(
        [FromBody] SmartAlertPagedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await alertService.GetPagedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<PagedResult<SmartAlertResponse>>.Success(data));
    }

    /// <summary>Süren uyarıyı kapatır; durum düzelip yeniden bozulana kadar tekrar bildirilmez.</summary>
    [HttpPost("alerts/dismiss")]
    public async Task<ActionResult<ApiResponse<SmartAlertResponse>>> DismissAlertAsync(
        [FromBody] DismissSmartAlertRequest request,
        CancellationToken cancellationToken)
    {
        var data = await alertService.DismissAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SmartAlertResponse>.Success(data));
    }
}
