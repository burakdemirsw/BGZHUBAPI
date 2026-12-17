using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using CartReminder.Application.DTOs;
using CartReminder.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.CartReminder;

/// <summary>
/// Panel: Sepet Hatırlatma uygulaması. E-ticaret sitesinde ödemesi bulunmayan siparişlerin müşterisine bir kez SMS gönderir,
/// istenirse hediye çeki açar. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur; başka şirketin kaydı bulunamadı döner.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("CART_REMINDER")]
[ApiController]
[Route("api/[controller]")]
public class CartReminderController(
    ICartReminderSettingService settingService,
    ICartReminderVoucherService voucherService,
    ICartReminderStatusService statusService,
    ICartReminderMessageService messageService,
    ICartReminderDispatchService dispatchService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    #region Ayarlar

    /// <summary>Şirketin ayarı, hediye çeki ayarı ve seçilebilecek e-ticaret siteleri / SMS terminalleri.</summary>
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<CartReminderSettingsResponse>>> GetSettingsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderSettingsResponse>.Success(await settingService.GetAsync(CurrentUserId, cancellationToken)));

    /// <summary>Uygulamayı açar / kapatır; siteyi ve SMS terminalini seçer. Açılınca yalnız sonraki siparişlere SMS gider.</summary>
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpPost("settings/save")]
    public async Task<ActionResult<ApiResponse<CartReminderSettingsResponse>>> SaveSettingsAsync(
        [FromBody] SaveCartReminderSettingsRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderSettingsResponse>.Success(await settingService.SaveAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Bekleme süresi, gönderim saatleri, SMS izni, en az tutar ve aynı müşteriye tekrar süresi.</summary>
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpPost("rules/save")]
    public async Task<ActionResult<ApiResponse<CartReminderSettingsResponse>>> SaveRulesAsync(
        [FromBody] SaveCartReminderRulesRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderSettingsResponse>.Success(await settingService.SaveRulesAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Çeksiz ve çekli SMS metni, mağaza bağlantısı.</summary>
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpPost("templates/save")]
    public async Task<ActionResult<ApiResponse<CartReminderSettingsResponse>>> SaveTemplatesAsync(
        [FromBody] SaveCartReminderTemplatesRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderSettingsResponse>.Success(await settingService.SaveTemplatesAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Hediye çekinin tipi (tutar / oran), değeri ve bütün kuralları.</summary>
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpPost("voucher/save")]
    public async Task<ActionResult<ApiResponse<CartReminderVoucherSettingResponse>>> SaveVoucherAsync(
        [FromBody] SaveCartReminderVoucherRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderVoucherSettingResponse>.Success(await voucherService.SaveAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Çekin sınırlanabileceği kategoriler ve markalar; siteden okunur.</summary>
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpGet("voucher/scopes")]
    public async Task<ActionResult<ApiResponse<CartReminderVoucherScopesResponse>>> GetVoucherScopesAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderVoucherScopesResponse>.Success(await voucherService.GetScopesAsync(CurrentUserId, cancellationToken)));

    /// <summary>Uygulamanın çalışmaya hazır olup olmadığı, son tarama ve gönderim sayıları.</summary>
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<CartReminderStatusResponse>>> GetStatusAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderStatusResponse>.Success(await statusService.GetAsync(CurrentUserId, cancellationToken)));

    /// <summary>Örnek bilgilerle deneme SMS'i; hatırlatma kaydına yazılmaz, sitede hediye çeki açılmaz.</summary>
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpPost("test-sms")]
    public async Task<ActionResult<ApiResponse<CartReminderTestResponse>>> SendTestAsync(
        [FromBody] SendCartReminderTestRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderTestResponse>.Success(await dispatchService.SendTestAsync(CurrentUserId, request, cancellationToken)));

    #endregion

    #region Hatırlatmalar

    /// <summary>Hatırlatma kayıtları, en yenisi önce.</summary>
    [MenuAccessRequired(MenuUrls.CartReminder)]
    [HttpPost("messages/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<CartReminderMessageResponse>>>> GetMessagesAsync(
        [FromBody] CartReminderMessagePagedRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<PagedResult<CartReminderMessageResponse>>.Success(await messageService.GetPagedAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Sitede son 24 saatte verilmiş, ödemesi bulunmayan siparişler; SMS gönderilmez.</summary>
    [MenuAccessRequired(MenuUrls.CartReminder)]
    [HttpGet("unpaid-orders")]
    public async Task<ActionResult<ApiResponse<List<CartReminderUnpaidOrderResponse>>>> GetUnpaidOrdersAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<List<CartReminderUnpaidOrderResponse>>.Success(await dispatchService.GetUnpaidOrdersAsync(CurrentUserId, cancellationToken)));

    /// <summary>Listedeki hatırlatmayı şimdi gönderir; SMS'i giden siparişe ikinci SMS gitmez.</summary>
    [MenuAccessRequired(MenuUrls.CartReminder)]
    [HttpPost("messages/send")]
    public async Task<ActionResult<ApiResponse<CartReminderMessageResponse>>> SendMessageAsync(
        [FromBody] SendCartReminderMessageRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderMessageResponse>.Success(await dispatchService.SendMessageAsync(CurrentUserId, request.Id, cancellationToken)));

    /// <summary>Sipariş numarasıyla hatırlatma gönderir; siparişin ödemesi yine siteden kontrol edilir.</summary>
    [MenuAccessRequired(MenuUrls.CartReminder)]
    [HttpPost("send")]
    public async Task<ActionResult<ApiResponse<CartReminderMessageResponse>>> SendOrderAsync(
        [FromBody] SendCartReminderOrderRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderMessageResponse>.Success(await dispatchService.SendOrderAsync(CurrentUserId, request.OrderNumber, cancellationToken)));

    #endregion
}
