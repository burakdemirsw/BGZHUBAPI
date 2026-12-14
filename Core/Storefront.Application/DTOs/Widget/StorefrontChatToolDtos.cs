namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Ziyaretçinin sohbette kullandığı araçlar; mağaza her birini ayrı açıp kapatır. IsPhotoEnabled: fotoğraf gönderip ürün arama.
/// IsVoiceEnabled: sesli mesaj. IsRatingEnabled: sohbeti 1-5 yıldızla puanlama. IsFeedbackEnabled: asistanın cevabının altındaki
/// Yeterli / Yetersiz düğmeleri.
/// </summary>
public record StorefrontChatToolSettings(
    bool IsPhotoEnabled,
    bool IsVoiceEnabled,
    bool IsRatingEnabled,
    bool IsFeedbackEnabled);
