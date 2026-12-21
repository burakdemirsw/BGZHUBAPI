using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>Müşteri paneli ayarlarının okunacağı şirket; kullanıcının erişimi serviste doğrulanır.</summary>
public sealed record WmsOrderTrackingPanelSettingsRequest(Guid CompanyId);

/// <summary>
/// Müşteri paneli ayar ekranı. Boş metin "ayarlanmadı" demektir: müşteri sayfası kendi metnini / rengini kullanır.
/// SMS metinleri geçerli hâliyle (şirket değeri → varsayılan), yanında varsayılanlarıyla döner.
/// </summary>
/// <param name="CompanyName">Marka adı boşsa müşteriye gösterilen ad.</param>
/// <param name="SmsEnabled">Hangi iade SMS'lerinin gönderileceği; hiç kaydedilmediyse hepsi açıktır.</param>
/// <param name="OrderStatusSettings">İade talebinde sitedeki siparişin geçeceği durumlar, kullanılan her site için.</param>
/// <param name="Promotion">Müşterinin sipariş sayfasındaki kampanya şeridi ve önerilen ürünler.</param>
/// <param name="ReturnRequiresDelivery">
/// İade talebi yalnız teslim edilen siparişe açılır; kapalıyken teslimat şartı yalnız kapıda ödemeli siparişlerdedir.
/// </param>
/// <param name="ReturnExcludedProducts">İade talebi açılamayan ürünler (stok kodu / barkod ve ürün adında geçen kelime).</param>
/// <param name="VerifyMethod">Müşterinin siparişini nasıl doğrulayacağı (Domain.Enums.OrderVerifyMethods: both / sms / phone).</param>
/// <param name="Theme">Müşteri sayfasının tasarımı (Wms.Domain.Enums.OrderTrackingPanelThemes); kaydedilmediyse classic.</param>
public sealed record WmsOrderTrackingPanelSettingsResponse(
    string CompanyName,
    string? BrandName,
    string? LogoUrl,
    string? AccentColor,
    string? SearchTitle,
    string? SearchDescription,
    string? SupportPhone,
    string? SupportWhatsapp,
    string? SupportEmail,
    string? PrivacyNoticeUrl,
    int VerificationCodeLifetimeSeconds,
    int VerificationResendSeconds,
    int LinkLifetimeDays,
    bool IsReturnRequestEnabled,
    int ReturnRequestDayLimit,
    int ReturnClaimValidDayLimit,
    WmsReturnClaimSmsTemplatesDto SmsTemplates,
    WmsReturnClaimSmsTemplatesDto DefaultSmsTemplates,
    WmsReturnClaimSmsEnabledDto SmsEnabled,
    IReadOnlyList<WmsReturnClaimOrderStatusSettingResponse> OrderStatusSettings,
    WmsOrderTrackingPromotionDto Promotion,
    bool ReturnRequiresDelivery,
    WmsReturnClaimExcludedProductsDto ReturnExcludedProducts,
    string VerifyMethod,
    string Theme);

/// <summary>Ekranın bütün alanları birlikte kaydedilir; boş metin varsayılana döner.</summary>
/// <param name="OrderStatusSettings">Site bazındaki sipariş durumu ayarları; null ise dokunulmaz.</param>
/// <param name="Promotion">Kampanya şeridi ve önerilen ürünler; null ise dokunulmaz.</param>
/// <param name="SmsEnabled">Hangi iade SMS'lerinin gönderileceği; null ise dokunulmaz.</param>
/// <param name="ReturnRequiresDelivery">İade talebi yalnız teslim edilen siparişe mi açılır; null ise dokunulmaz.</param>
/// <param name="ReturnExcludedProducts">İade talebi açılamayan ürünler; null ise dokunulmaz.</param>
/// <param name="VerifyMethod">Doğrulama yöntemi (both / sms / phone); null ise dokunulmaz.</param>
/// <param name="Theme">Müşteri sayfasının tasarımı (classic / route / receipt / showcase); null ise dokunulmaz.</param>
public sealed record SaveWmsOrderTrackingPanelSettingsRequest(
    Guid CompanyId,
    string? BrandName,
    string? LogoUrl,
    string? AccentColor,
    string? SearchTitle,
    string? SearchDescription,
    string? SupportPhone,
    string? SupportWhatsapp,
    string? SupportEmail,
    string? PrivacyNoticeUrl,
    int VerificationCodeLifetimeSeconds,
    int VerificationResendSeconds,
    int LinkLifetimeDays,
    bool IsReturnRequestEnabled,
    int ReturnRequestDayLimit,
    int ReturnClaimValidDayLimit,
    WmsReturnClaimSmsTemplatesDto? SmsTemplates,
    IReadOnlyList<SaveWmsReturnClaimOrderStatusSettingRequest>? OrderStatusSettings = null,
    WmsOrderTrackingPromotionDto? Promotion = null,
    WmsReturnClaimSmsEnabledDto? SmsEnabled = null,
    bool? ReturnRequiresDelivery = null,
    WmsReturnClaimExcludedProductsDto? ReturnExcludedProducts = null,
    string? VerifyMethod = null,
    string? Theme = null);

/// <summary>İade talebi SMS metinleri; {claimNumber}, {orderNumber}, {brandName}, {note} ve {cargoCode} yer tutucularını taşır.</summary>
public sealed record WmsReturnClaimSmsTemplatesDto(string? Created, string? Approved, string? Rejected);

/// <summary>İade talebi SMS'lerinin açık / kapalı durumu; kapalı SMS hiçbir durumda gönderilmez.</summary>
public sealed record WmsReturnClaimSmsEnabledDto(bool Created, bool Approved, bool Rejected);
