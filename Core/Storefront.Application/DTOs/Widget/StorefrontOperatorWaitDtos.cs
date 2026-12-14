namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// İdare etme modu: yetkiliye bildirilen talebe Minutes (5-240) dakika içinde cevap yazılmazsa müşteriye bir kez Message yazılır
/// (en fazla 300 karakter; boşsa hazır metin). Yalnız "Yetkiliye bildireyim mi?" sorusu açıkken çalışır.
/// </summary>
public record StorefrontOperatorWaitSettings(bool IsEnabled, int Minutes, string? Message);
