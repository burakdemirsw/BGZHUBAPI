using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Storefront.Application.DTOs.Attribution;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Müşteriye açık site chatbotu uçları: e-ticaret sitesine gömülen widget bunları çağırır.
/// Uçlar <c>[AllowAnonymous]</c> ile tek tek işaretlenir (sınıf düzeyinde kullanılmaz, bkz. OrderTrackingController).
/// Siteler farklı alan adlarından çağırdığı için ayrı CORS kuralı (<see cref="CorsPolicyName"/>) ve IP başına istek
/// sınırı uygulanır; asıl site kontrolü servis katmanında widget'ın izinli alan adlarıyla yapılır. Ziyaretçinin
/// işlemleri <see cref="RateLimitPolicyName"/>, widget'ın kendiliğinden attığı istekler
/// <see cref="BackgroundRateLimitPolicyName"/> ile ayrı sayılır: açık sohbetlerin yoklaması mesaj göndermeyi engellemez.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("storefront-chat")]
[EnableCors(CorsPolicyName)]
[EnableRateLimiting(RateLimitPolicyName)]
public class StorefrontChatController(IStorefrontChatService chatService) : ControllerBase
{
    public const string CorsPolicyName = "StorefrontWidget";
    public const string RateLimitPolicyName = "storefront-chat";
    /// <summary>Widget'ın kendiliğinden attığı, AI ve site çağrısı yapmayan istekler (ayar, yoklama, yazıyor bilgisi).</summary>
    public const string BackgroundRateLimitPolicyName = "storefront-chat-background";
    /// <summary>
    /// Ürün sayfasındaki pencereler (Bedenimi Bul, Ne Zaman Gelir?, Gelince Haber Ver, Kombinini Gör, Üzerimde Gör); beden her sayfa
    /// açılışında da sorulur, mesaj sınırından ayrı sayılır.
    /// </summary>
    public const string SizeAdviceRateLimitPolicyName = "storefront-size-advice";

    /// <summary>Widget'ın görünüm ayarları (başlık, açılış mesajı, konum, renk).</summary>
    [AllowAnonymous]
    [HttpPost("config")]
    [EnableRateLimiting(BackgroundRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<StorefrontChatConfigResponse>>> GetConfigAsync(
        [FromBody] StorefrontChatConfigRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetConfigAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontChatConfigResponse>.Success(data));
    }

    /// <summary>Sohbet oturumu açar ya da tarayıcıdaki token'la sürdürür; geçmiş mesajlarla döner.</summary>
    [AllowAnonymous]
    [HttpPost("session")]
    public async Task<ActionResult<ApiResponse<StorefrontChatSessionResponse>>> StartSessionAsync(
        [FromBody] StartStorefrontChatSessionRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.StartSessionAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontChatSessionResponse>.Success(data));
    }

    /// <summary>Sepet hatırlatma SMS'indeki bağlantı açıldı: sepet bu tarayıcının sohbetinde gösterilir.</summary>
    [AllowAnonymous]
    [HttpPost("resume-cart")]
    public async Task<ActionResult<ApiResponse<StorefrontChatSessionResponse>>> ResumeCartAsync(
        [FromBody] ResumeStorefrontCartRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.ResumeCartAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontChatSessionResponse>.Success(data));
    }

    /// <summary>Ziyaretçinin sohbet başında girdiği cep telefonu (widget ayarı açıksa mesajdan önce zorunlu).</summary>
    [AllowAnonymous]
    [HttpPost("phone")]
    public async Task<ActionResult<ApiResponse<StorefrontChatPhoneResponse>>> SetPhoneAsync(
        [FromBody] SetStorefrontChatPhoneRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.SetPhoneAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontChatPhoneResponse>.Success(data));
    }

    /// <summary>
    /// Ürün sayfasına bu ürün için düğmesi konacak araçlar (size, stock_alert, delivery, combine, try_on), her biri ayrı düğme. Araç sohbette başlar (action:
    /// recommend_size, create_stock_alert, create_try_on; isProductPage); sohbet oturumu gerekmez.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("page-tools")]
    [EnableRateLimiting(BackgroundRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<StorefrontPageToolsResponse>>> GetPageToolsAsync(
        [FromBody] StorefrontPageToolsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetPageToolsAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontPageToolsResponse>.Success(data));
    }

    /// <summary>
    /// Ürün sayfasındaki "Bedenimi Bul": ölçü verilmezse ürüne beden önerilebiliyorsa formu döner (oturum gerekmez), verilirse bedeni
    /// söyler (sayfadaki pencere; ad soyad ve telefon alınmış oturum ister). Müşteriyi sohbete aktaran mağazada beden sohbettedir
    /// (action: recommend_size).
    /// </summary>
    [AllowAnonymous]
    [HttpPost("size-advice")]
    [EnableRateLimiting(SizeAdviceRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<StorefrontSizeAdviceResponse>>> GetSizeAdviceAsync(
        [FromBody] StorefrontSizeAdviceRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetSizeAdviceAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontSizeAdviceResponse>.Success(data));
    }

    /// <summary>
    /// Ürün sayfasındaki "Ne Zaman Gelir?" penceresi: il verilmezse bu üründe formu döner (oturum gerekmez), verilirse tahmini teslimi
    /// söyler (ad soyad ve telefon alınmış oturum ister). Müşteriyi sohbete aktaran mağazada tarih sohbettedir (action: estimate_delivery).
    /// </summary>
    [AllowAnonymous]
    [HttpPost("delivery-estimate")]
    [EnableRateLimiting(SizeAdviceRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<StorefrontDeliveryPageResponse>>> GetDeliveryEstimateAsync(
        [FromBody] StorefrontDeliveryPageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetDeliveryEstimateAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontDeliveryPageResponse>.Success(data));
    }

    /// <summary>
    /// Ürün sayfasındaki "Gelince Haber Ver" penceresi: seçenek verilmezse bu ürünün tükenen seçenekleri (oturum gerekmez), verilirse
    /// istek kaydedilir. Müşteriyi sohbete aktaran mağazada istek sohbettedir (action: create_stock_alert).
    /// </summary>
    [AllowAnonymous]
    [HttpPost("stock-alert")]
    [EnableRateLimiting(SizeAdviceRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<StorefrontStockAlertPageResponse>>> GetStockAlertPageAsync(
        [FromBody] StorefrontStockAlertPageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetStockAlertPageAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontStockAlertPageResponse>.Success(data));
    }

    /// <summary>
    /// Ürün sayfasındaki "Kombinini Gör" penceresi: önerilen ürünler. Müşteriyi sohbete aktaran mağazada ürünler sohbettedir
    /// (action: show_combination).
    /// </summary>
    [AllowAnonymous]
    [HttpPost("combination")]
    [EnableRateLimiting(SizeAdviceRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<StorefrontCombinationPageResponse>>> GetCombinationPageAsync(
        [FromBody] StorefrontCombinationPageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetCombinationPageAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontCombinationPageResponse>.Success(data));
    }

    /// <summary>
    /// Ürün sayfasındaki "Üzerimde Gör" penceresi: form, görseli sıraya alma ya da sıradaki görselin durumu (pencere yoklar).
    /// Müşteriyi sohbete aktaran mağazada görsel sohbettedir (action: create_try_on).
    /// </summary>
    [AllowAnonymous]
    [HttpPost("try-on")]
    [EnableRateLimiting(SizeAdviceRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<StorefrontTryOnPageResponse>>> GetTryOnPageAsync(
        [FromBody] StorefrontTryOnPageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetTryOnPageAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontTryOnPageResponse>.Success(data));
    }

    /// <summary>Adres formunun listesi: ilin ilçeleri ya da (district verilirse) ilçenin mahalle ve köyleri.</summary>
    [AllowAnonymous]
    [HttpPost("address-options")]
    [EnableRateLimiting(BackgroundRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<StorefrontAddressOptionsResponse>>> GetAddressOptionsAsync(
        [FromBody] StorefrontAddressOptionsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetAddressOptionsAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontAddressOptionsResponse>.Success(data));
    }

    /// <summary>Değişim formunda seçilen ürünlerin yerine istenebilecek beden / renkler (telefonu doğrulanmış ziyaretçinin siparişi).</summary>
    [AllowAnonymous]
    [HttpPost("return-variants")]
    public async Task<ActionResult<ApiResponse<StorefrontReturnVariantsResponse>>> GetReturnVariantsAsync(
        [FromBody] StorefrontReturnVariantsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetReturnVariantsAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontReturnVariantsResponse>.Success(data));
    }

    /// <summary>Ziyaretçi mesajını kaydeder ve sohbetin cevabını döner.</summary>
    [AllowAnonymous]
    [HttpPost("message")]
    public async Task<ActionResult<ApiResponse<SendStorefrontChatMessageResponse>>> SendMessageAsync(
        [FromBody] SendStorefrontChatMessageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.SendMessageAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<SendStorefrontChatMessageResponse>.Success(data));
    }

    /// <summary>Ziyaretçi resim olarak açılamayan bir dosya seçti; dosya resim ya da PDF değilse ziyaretçi engellenir.</summary>
    [AllowAnonymous]
    [HttpPost("file")]
    public async Task<ActionResult<ApiResponse<StorefrontChatFileResponse>>> ReportFileAsync(
        [FromBody] ReportStorefrontChatFileRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.ReportFileAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontChatFileResponse>.Success(data));
    }

    /// <summary>Oturumun son mesajları.</summary>
    [AllowAnonymous]
    [HttpPost("history")]
    [EnableRateLimiting(BackgroundRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<SendStorefrontChatMessageResponse>>> GetHistoryAsync(
        [FromBody] StorefrontChatHistoryRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetHistoryAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<SendStorefrontChatMessageResponse>.Success(data));
    }

    /// <summary>Ziyaretçi yazıyor: panelin açık Sohbetler ekranında birkaç saniye görünür, kaydedilmez.</summary>
    [AllowAnonymous]
    [HttpPost("typing")]
    [EnableRateLimiting(BackgroundRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<bool>>> NotifyTypingAsync(
        [FromBody] StorefrontChatTypingRequest request,
        CancellationToken cancellationToken)
    {
        await chatService.NotifyTypingAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    /// <summary>Ziyaretçinin sohbete verdiği puan (1-5) ve isteğe bağlı yorumu.</summary>
    [AllowAnonymous]
    [HttpPost("rate")]
    public async Task<ActionResult<ApiResponse<StorefrontChatRatingResponse>>> RateAsync(
        [FromBody] RateStorefrontChatRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.RateAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontChatRatingResponse>.Success(data));
    }

    /// <summary>Ziyaretçinin asistanın bir cevabını değerlendirmesi: yeterli, yetersiz ya da (boş) değerlendirmeyi kaldırma.</summary>
    [AllowAnonymous]
    [HttpPost("feedback")]
    public async Task<ActionResult<ApiResponse<StorefrontMessageFeedbackResponse>>> SetFeedbackAsync(
        [FromBody] SetStorefrontMessageFeedbackRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.SetFeedbackAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontMessageFeedbackResponse>.Success(data));
    }

    /// <summary>
    /// Sohbet düğmesine, yönlendirmeye, ürün düğmesine ya da "Powered by" bağlantısına tıklandı (paneldeki tıklama verileri). Widget cevabı beklemez.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("click")]
    public async Task<ActionResult<ApiResponse<bool>>> RecordClickAsync(
        [FromBody] StorefrontClickRequest request,
        CancellationToken cancellationToken)
    {
        await chatService.RecordClickAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    /// <summary>
    /// Sohbet eden ziyaretçi sitede sipariş verdi (widget sipariş sonu sayfasında bildirir; Raporlar → Sohbetten gelen satış).
    /// Eşleşmeyen bildirim de başarılı döner; widget cevabı beklemez.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("site-order")]
    [EnableRateLimiting(BackgroundRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<bool>>> RecordSiteOrderAsync(
        [FromBody] StorefrontSiteOrderRequest request,
        CancellationToken cancellationToken)
    {
        await chatService.RecordSiteOrderAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    /// <summary>
    /// Kart düğmesinin işlemi: add_to_cart, view_cart, update_cart_quantity, remove_from_cart. Sonuç asistan mesajı
    /// (kartıyla) olarak döner ve geçmişe yazılır. Fiyat istekten alınmaz.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("action")]
    public async Task<ActionResult<ApiResponse<SendStorefrontChatMessageResponse>>> ExecuteActionAsync(
        [FromBody] StorefrontChatActionRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.ExecuteActionAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<SendStorefrontChatMessageResponse>.Success(data));
    }

    /// <summary>Ziyaretçinin bir cevaba bıraktığı emoji; boş değer tepkiyi kaldırır.</summary>
    [AllowAnonymous]
    [HttpPost("reaction")]
    public async Task<ActionResult<ApiResponse<StorefrontChatReactionResponse>>> SetReactionAsync(
        [FromBody] SetStorefrontChatReactionRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.SetReactionAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontChatReactionResponse>.Success(data));
    }

    /// <summary>Temsilcinin mesajındaki bağlantının önizlemesi (başlık, açıklama, görsel); önizlenemiyorsa data boştur.</summary>
    [AllowAnonymous]
    [HttpPost("link-preview")]
    [EnableRateLimiting(BackgroundRateLimitPolicyName)]
    public async Task<ActionResult<ApiResponse<StorefrontLinkPreviewResponse?>>> GetLinkPreviewAsync(
        [FromBody] StorefrontChatLinkPreviewRequest request,
        CancellationToken cancellationToken)
    {
        var data = await chatService.GetLinkPreviewAsync(request, GetClientContext(), cancellationToken);
        return Ok(ApiResponse<StorefrontLinkPreviewResponse?>.Success(data));
    }

    /// <summary>Test bayrağı adreste durur (başlıkta değil): yeni başlık CORS ön isteğini değiştirirdi.</summary>
    private StorefrontClientContext GetClientContext() => new(
        Request.Headers.Origin.ToString(),
        ClientIp.Get(HttpContext)?.ToString(),
        Request.Headers.UserAgent.ToString(),
        Request.Query["test"] == "1");
}
