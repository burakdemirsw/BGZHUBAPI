using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Sipariş takip / iade ekranının şirket bazlı görünüm ve gönderim ayarları.
/// Marka adı ayarda boşsa şirketin adı döner; diğer görünüm alanları boşsa sayfa kendi metnini / rengini kullanır.
/// </summary>
/// <param name="VerificationResendSeconds">Aynı siparişe yeni doğrulama kodu istemeden önce beklenecek süre (0 = beklenmez).</param>
/// <param name="VerifyMethod">
/// Müşterinin siparişini nasıl doğrulayacağı (Domain.Enums.OrderVerifyMethods): both (müşteri seçer), sms, phone. Doğrulama uçları
/// da uygular.
/// </param>
/// <param name="Theme">Sayfanın tasarımı (Wms.Domain.Enums.OrderTrackingPanelThemes): classic, route, receipt, showcase.</param>
public sealed record WmsOrderTrackingBrandResponse(
    Guid CompanyId,
    string BrandName,
    string? LogoUrl,
    string? SmsExtensionCode,
    string? AccentColor,
    string? SearchTitle,
    string? SearchDescription,
    string? SupportPhone,
    string? SupportWhatsapp,
    string? SupportEmail,
    string? PrivacyNoticeUrl,
    bool IsReturnRequestEnabled,
    int VerificationResendSeconds,
    string VerifyMethod,
    string Theme);
