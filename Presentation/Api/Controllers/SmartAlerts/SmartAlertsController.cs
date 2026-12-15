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
/// Panel: Akıllı Uyarılar uygulaması. E-ticaret sitesi ve pazaryerinde dikkat gerektiren durumlar (çok satan ürün tükendi,
/// kargo süresi doluyor …) bulununca uyarı açılır ve telefona bildirilir. Şirket istekte gelmez, oturumdaki kullanıcıdan
/// okunur; başka şirketin kaydı bulunamadı döner.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("SMART_ALERTS")]
[ApiController]
[Route("api/[controller]")]
public class SmartAlertsController(
    ISmartAlertSettingService settingService,
    ISmartAlertRuleService ruleService,
    ISmartAlertProductService productService,
    ISmartAlertService alertService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Uygulamanın durumu, izlenebilecek satış kanalları ve uyarı sayıları.</summary>
    [HttpGet("overview")]
    public async Task<ActionResult<ApiResponse<SmartAlertOverviewResponse>>> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var data = await settingService.GetOverviewAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<SmartAlertOverviewResponse>.Success(data));
    }

    /// <summary>Uygulamayı açar / kapatır ve izlenecek kanalları seçer. Kapanınca süren uyarılar da kapanır.</summary>
    [HttpPost("settings/save")]
    [MenuAccessRequired(MenuUrls.SmartAlertSettings)]
    public async Task<ActionResult<ApiResponse<SmartAlertOverviewResponse>>> SaveSettingsAsync(
        [FromBody] SaveSmartAlertSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await settingService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SmartAlertOverviewResponse>.Success(data));
    }

    /// <summary>Kanalları sıraya alır; siparişler, stoklar ve uyarılar birkaç dakika içinde yenilenir.</summary>
    [HttpPost("check")]
    public async Task<ActionResult<ApiResponse<object>>> RequestCheckAsync(CancellationToken cancellationToken)
    {
        await settingService.RequestCheckAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<object>.Success(new { }));
    }

    /// <summary>Uyarı durumları: açık / kapalı, sınırları ve seçili kanallarla çalışıp çalışamayacağı.</summary>
    [HttpGet("rules")]
    public async Task<ActionResult<ApiResponse<List<SmartAlertRuleResponse>>>> GetRulesAsync(CancellationToken cancellationToken)
    {
        var data = await ruleService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<SmartAlertRuleResponse>>.Success(data));
    }

    /// <summary>Uyarı durumlarını topluca kaydeder; istekte olmayan uyarı, sınır ve ürün seçimi değişmez.</summary>
    [HttpPost("rules/save")]
    [MenuAccessRequired(MenuUrls.SmartAlertSettings)]
    public async Task<ActionResult<ApiResponse<List<SmartAlertRuleResponse>>>> SaveRulesAsync(
        [FromBody] SaveSmartAlertRulesRequest request,
        CancellationToken cancellationToken)
    {
        var data = await ruleService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<List<SmartAlertRuleResponse>>.Success(data));
    }

    /// <summary>İzlenen sitelerin ürünleri; ürün bazlı uyarılar için elle seçilir. Ürünler sitenin ilk okumasından sonra gelir.</summary>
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
