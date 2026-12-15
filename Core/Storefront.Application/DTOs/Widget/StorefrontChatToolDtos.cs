namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Ziyaretçinin sohbette kullandığı araçlar; mağaza her birini ayrı açıp kapatır. IsPhotoEnabled: fotoğraf gönderip ürün arama.
/// IsVoiceEnabled: sesli mesaj. IsRatingEnabled: sohbeti 1-5 yıldızla puanlama. IsFeedbackEnabled: asistanın cevabının altındaki
/// Yeterli / Yetersiz düğmeleri. IsTryOnEnabled: ürünün ziyaretçide nasıl duracağını gösteren tahmini görsel (AI kredisi harcar);
/// TryOnDailyLimit: mağazanın bir günde oluşturabileceği görsel sayısı.
/// </summary>
public record StorefrontChatToolSettings(
    bool IsPhotoEnabled,
    bool IsVoiceEnabled,
    bool IsRatingEnabled,
    bool IsFeedbackEnabled,
    bool IsTryOnEnabled = false,
    int TryOnDailyLimit = 20);
