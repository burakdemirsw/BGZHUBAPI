using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Attribution;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Widget;

namespace Storefront.Application.Services;

/// <summary>
/// Müşteriye açık sohbet uçları. Her istek widget anahtarı + izinli domain ile doğrulanır;
/// oturum gerektirenlerde token da doğrulanır.
/// </summary>
public interface IStorefrontChatService
{
    /// <summary>Widget'ın görünüm ayarları.</summary>
    Task<StorefrontChatConfigResponse> GetConfigAsync(StorefrontChatConfigRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Oturumu açar ya da geçerli token'la sürdürür; geçmiş mesajlarla döner.</summary>
    Task<StorefrontChatSessionResponse> StartSessionAsync(StartStorefrontChatSessionRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Sepet hatırlatma SMS'indeki bağlantı: oturumu sürdürür ya da açar ve sepeti sohbette gösterir.</summary>
    Task<StorefrontChatSessionResponse> ResumeCartAsync(ResumeStorefrontCartRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Ziyaretçinin sohbet başında girdiği cep telefonunu oturuma yazar (widget ayarı açıksa mesajdan önce zorunlu).</summary>
    Task<StorefrontChatPhoneResponse> SetPhoneAsync(SetStorefrontChatPhoneRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Ürün sayfasındaki düğmede bu ürün için hangi araçlar dönsün ("Bedenimi Bul", "Gelince Haber Ver", "Üzerimde Gör").</summary>
    Task<StorefrontPageToolsResponse> GetPageToolsAsync(StorefrontPageToolsRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasındaki "Bedenimi Bul": ölçü verilmezse düğme bu üründe çıksın mı, verilirse önerilen beden (mağaza müşteriyi sohbete
    /// aktarmıyorsa; sohbete yazılmaz). Ad soyad ya da telefon alınmadıysa beden söylenmez (STOREFRONT_129).
    /// </summary>
    Task<StorefrontSizeAdviceResponse> GetSizeAdviceAsync(StorefrontSizeAdviceRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasındaki "Ne Zaman Gelir?" penceresi (mağaza müşteriyi sohbete aktarmıyorsa; sohbete yazılmaz): il verilmezse bu üründe
    /// form, verilirse tahmini teslim. Ad soyad ya da telefon alınmadıysa tarih söylenmez (STOREFRONT_129).
    /// </summary>
    Task<StorefrontDeliveryPageResponse> GetDeliveryEstimateAsync(StorefrontDeliveryPageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasındaki "Gelince Haber Ver" penceresi (mağaza müşteriyi sohbete aktarmıyorsa; sohbete yazılmaz): seçenek verilmezse
    /// tükenen seçenekler, verilirse istek kaydedilir. Mağaza istiyorsa ad soyad ya da telefon alınmadan kaydedilmez (STOREFRONT_129).
    /// </summary>
    Task<StorefrontStockAlertPageResponse> GetStockAlertPageAsync(StorefrontStockAlertPageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasındaki "Kombinini Gör" penceresi (mağaza müşteriyi sohbete aktarmıyorsa; sohbete yazılmaz): önerilen ürünler. Mağaza
    /// istiyorsa ad soyad ya da telefon alınmadıysa ürünler dönmez (IsContactMissing).
    /// </summary>
    Task<StorefrontCombinationPageResponse> GetCombinationPageAsync(StorefrontCombinationPageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasındaki "Üzerimde Gör" penceresi (mağaza müşteriyi sohbete aktarmıyorsa; sohbete yazılmaz): form, görseli sıraya alma
    /// ya da sıradaki görselin durumu. Mağaza istiyorsa ad soyad ya da telefon alınmadan görsel hazırlanmaz (STOREFRONT_129).
    /// </summary>
    Task<StorefrontTryOnPageResponse> GetTryOnPageAsync(StorefrontTryOnPageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Adres formunun ilçe / mahalle listesi.</summary>
    Task<StorefrontAddressOptionsResponse> GetAddressOptionsAsync(StorefrontAddressOptionsRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>
    /// Değişim formunda seçilen ürünlerin yerine istenebilecek beden / renkler; siteden canlı okunur. Telefonu doğrulanmamış
    /// ziyaretçiye ve başkasının siparişine döndürülmez. Sohbete yazılmaz.
    /// </summary>
    Task<StorefrontReturnVariantsResponse> GetReturnVariantsAsync(StorefrontReturnVariantsRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Ziyaretçi mesajını kaydeder ve sohbetin cevabını döner.</summary>
    Task<SendStorefrontChatMessageResponse> SendMessageAsync(SendStorefrontChatMessageRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Ziyaretçi resim olarak açılamayan bir dosya seçti: dosya resim ya da PDF değilse numarası engellenir, sohbeti kapanır.</summary>
    Task<StorefrontChatFileResponse> ReportFileAsync(ReportStorefrontChatFileRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Oturumun son mesajları (eskiden yeniye).</summary>
    Task<SendStorefrontChatMessageResponse> GetHistoryAsync(StorefrontChatHistoryRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Ziyaretçinin sohbete verdiği puanı (1-5) ve yorumunu kaydeder; daha önce puan verdiyse değiştirir.</summary>
    Task<StorefrontChatRatingResponse> RateAsync(RateStorefrontChatRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Ziyaretçinin asistanın bir cevabını yeterli / yetersiz bulduğunu kaydeder ya da değerlendirmesini kaldırır.</summary>
    Task<StorefrontMessageFeedbackResponse> SetFeedbackAsync(SetStorefrontMessageFeedbackRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Ziyaretçi bir cevaba (asistan / temsilci) emoji bırakır ya da (boşsa) kaldırır.</summary>
    Task<StorefrontChatReactionResponse> SetReactionAsync(SetStorefrontChatReactionRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Temsilcinin mesajındaki ilk bağlantının önizlemesi; yoksa null.</summary>
    Task<StorefrontLinkPreviewResponse?> GetLinkPreviewAsync(StorefrontChatLinkPreviewRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Ziyaretçi yazıyor: panelin açık Sohbetler ekranlarına iletilir, kaydedilmez. Engellenen ziyaretçininki iletilmez.</summary>
    Task NotifyTypingAsync(StorefrontChatTypingRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Sohbet düğmesine, yönlendirmeye ya da ürün düğmesine yapılan tıklamayı kaydeder; sohbet oturumu gerekmez.</summary>
    Task RecordClickAsync(StorefrontClickRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Sohbet eden ziyaretçinin sitede verdiği siparişi sohbete bağlar (Raporlar → Sohbetten gelen satış).</summary>
    Task RecordSiteOrderAsync(StorefrontSiteOrderRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);

    /// <summary>Kart düğmesinin işlemini (sepete ekle, sepeti göster, adet değiştir, çıkar) çalıştırır; sonucu asistan mesajı olarak döner.</summary>
    Task<SendStorefrontChatMessageResponse> ExecuteActionAsync(StorefrontChatActionRequest request, StorefrontClientContext client, CancellationToken cancellationToken = default);
}
