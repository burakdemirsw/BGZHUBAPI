using Ai.Application.Services;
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
[AiActionApp("Sepet Hatırlatma")]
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
    [AiAction("cart_reminder.get_settings", AiAppActionKind.Read, "Uygulama açık mı, seçili e-ticaret sitesi ve SMS terminali, bekleme süresi, gönderim saatleri, SMS izni, en az sipariş tutarı, aynı numaraya tekrar süresi, SMS metinleri ve hediye çeki ayarı; seçilebilecek siteler, SMS terminalleri ve metindeki yer tutucular.")]
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<CartReminderSettingsResponse>>> GetSettingsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderSettingsResponse>.Success(await settingService.GetAsync(CurrentUserId, cancellationToken)));

    /// <summary>Uygulamayı açar / kapatır; siteyi ve SMS terminalini seçer. Açılınca yalnız sonraki siparişlere SMS gider.</summary>
    [AiAction("cart_reminder.save_settings", AiAppActionKind.Change, "Uygulamayı açar / kapatır; ödemesi bulunmayan siparişleri izlenecek e-ticaret sitesini ve SMS'in gideceği terminali seçer. Açılınca yalnız bundan sonra verilen siparişlere SMS gider.", CurrentValueAction = "cart_reminder.get_settings", Guidance = "sourceCompanyExtensionId: get_settings → sourceOptions, smsCompanyExtensionId: smsOptions (companyExtensionId; isEnabled ve isSupported true olan). Açmak için ikisi de seçili olmalıdır. Yalnız açıp kapatırken bugünkü seçimleri de gönder. Listede olmayan site / terminal önce Eklentiler'den eklenir; kullanıcıya söyle.")]
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpPost("settings/save")]
    public async Task<ActionResult<ApiResponse<CartReminderSettingsResponse>>> SaveSettingsAsync(
        [FromBody] SaveCartReminderSettingsRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderSettingsResponse>.Success(await settingService.SaveAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Bekleme süresi, gönderim saatleri, SMS izni, en az tutar ve aynı müşteriye tekrar süresi.</summary>
    [AiAction("cart_reminder.save_rules", AiAppActionKind.Change, "Kime ve ne zaman SMS gideceğini kaydeder: siparişten sonra bekleme süresi, gönderim saatleri, yalnız SMS izni olan üyelere gönderme, en az sipariş tutarı, aynı numaraya tekrar süresi.", CurrentValueAction = "cart_reminder.get_settings", Guidance = "Bugünkü değerlerin tamamını gönder, yalnız istenen alanı değiştir. delayMinutes: siparişten sonra beklenen dakika. sendStart / sendEnd: HH:mm, Türkiye saati; aralık dışındaki SMS sonraki açılışa kalır. requiresSmsPermission: yalnız sitede SMS izni olan üyelere. minimumOrderAmount ve phoneCooldownDays (gün): 0 sınır yok demektir.")]
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpPost("rules/save")]
    public async Task<ActionResult<ApiResponse<CartReminderSettingsResponse>>> SaveRulesAsync(
        [FromBody] SaveCartReminderRulesRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderSettingsResponse>.Success(await settingService.SaveRulesAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Çeksiz ve çekli SMS metni, mağaza bağlantısı.</summary>
    [AiAction("cart_reminder.save_templates", AiAppActionKind.Change, "Hediye çekisiz ve hediye çekli SMS metinlerini ve SMS'teki mağaza bağlantısını kaydeder.", CurrentValueAction = "cart_reminder.get_settings", Guidance = "İki metni de gönder (template: çeksiz, voucherTemplate: çekli), yalnız istenen metni değiştir. Yalnız get_settings → placeholders'taki yer tutucular kullanılır; isVoucherOnly olanlar yalnız çekli metinde geçer, çekli metinde çek kodu yer tutucusu bulunmalıdır. storeUrl boşsa sitenin adresi kullanılır. Metin müşteriye gider; yeni metni kullanıcıya göster.")]
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpPost("templates/save")]
    public async Task<ActionResult<ApiResponse<CartReminderSettingsResponse>>> SaveTemplatesAsync(
        [FromBody] SaveCartReminderTemplatesRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderSettingsResponse>.Success(await settingService.SaveTemplatesAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Hediye çekinin tipi (tutar / oran), değeri ve bütün kuralları.</summary>
    [AiAction("cart_reminder.save_voucher", AiAppActionKind.Change, "Hatırlatmayla verilen hediye çekini açar / kapatır ve kurallarını kaydeder: tutar ya da oran, değer, en az alışveriş tutarı, geçerlilik günü, kullanım sayısı, kod başı, indirimli ürünlerde ve başka kampanyalarla geçerliliği, ücretsiz kargo, kategori / marka, geçtiği kanallar.", CurrentValueAction = "cart_reminder.get_settings", Guidance = "Bugünkü çek ayarının (get_settings → voucher) tamamını gönder, yalnız istenen alanı değiştir. discountType: amount (tutar) ya da percent (oran). categoryCode / brandCode cart_reminder.get_voucher_scopes'tan; boşsa bütün kategoriler / markalar. Sitede karşılığı olmayan seçenek (seçili sitenin features.voucherOptions'ında yoksa) kaydedilmez. Çek yalnız features.supportsVoucher true olan sitede açılır. Sitede kanal seçeneği varsa web, mobil, Android ve iOS'tan en az biri açık olmalıdır.")]
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpPost("voucher/save")]
    public async Task<ActionResult<ApiResponse<CartReminderVoucherSettingResponse>>> SaveVoucherAsync(
        [FromBody] SaveCartReminderVoucherRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderVoucherSettingResponse>.Success(await voucherService.SaveAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Çekin sınırlanabileceği kategoriler ve markalar; siteden okunur.</summary>
    [AiAction("cart_reminder.get_voucher_scopes", AiAppActionKind.Read, "Hediye çekinin sınırlanabileceği kategoriler ve markalar (sitenin aktif kayıtları, koduyla).")]
    [MenuAccessRequired(MenuUrls.CartReminderSettings)]
    [HttpGet("voucher/scopes")]
    public async Task<ActionResult<ApiResponse<CartReminderVoucherScopesResponse>>> GetVoucherScopesAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<CartReminderVoucherScopesResponse>.Success(await voucherService.GetScopesAsync(CurrentUserId, cancellationToken)));

    /// <summary>Uygulamanın çalışmaya hazır olup olmadığı, son tarama ve gönderim sayıları.</summary>
    [AiAction("cart_reminder.get_status", AiAppActionKind.Read, "Uygulama çalışmaya hazır mı ve onu engelleyen eksikler, son tarama, bekleyen / bugün giden / giden / gönderilemeyen SMS sayıları, açılamayan hediye çekleri.")]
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
    [AiAction("cart_reminder.list_messages", AiAppActionKind.Read, "Hatırlatma kayıtları (en yeni önce): sipariş numarası, müşteri adı ya da çek koduyla aranır, duruma ve tarihe göre süzülür. Telefonlar maskelidir.", Guidance = "statusCode: 1 Bekliyor, 2 Gönderiliyor, 3 Gönderildi, 4 Gönderilemedi, 5 Gönderilmedi (neden reasonMessage'ta). startDate / endDate yyyy-MM-dd, ikisi de dahil; kaydın açıldığı gündür. Sayfa boyutu en çok 100.")]
    [MenuAccessRequired(MenuUrls.CartReminder)]
    [HttpPost("messages/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<CartReminderMessageResponse>>>> GetMessagesAsync(
        [FromBody] CartReminderMessagePagedRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<PagedResult<CartReminderMessageResponse>>.Success(await messageService.GetPagedAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Sitede son 24 saatte verilmiş, ödemesi bulunmayan siparişler; SMS gönderilmez.</summary>
    [AiAction("cart_reminder.list_unpaid_orders", AiAppActionKind.Read, "Sitede son 24 saatte verilmiş, ödemesi bulunmayan siparişler ve hatırlatma durumları; SMS gönderilmez.", HiddenFields = new[] { "reference" })]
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
