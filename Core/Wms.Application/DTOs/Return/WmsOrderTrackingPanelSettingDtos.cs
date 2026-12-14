using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Return;

/// <summary>Müşteri paneli ayarlarının okunacağı şirket; kullanıcının erişimi serviste doğrulanır.</summary>
public sealed record WmsOrderTrackingPanelSettingsRequest(Guid CompanyId);

/// <summary>
/// Müşteri paneli ayar ekranı. Boş metin "ayarlanmadı" demektir: müşteri sayfası kendi metnini / rengini kullanır.
/// SMS metinleri geçerli hâliyle (şirket değeri → varsayılan), yanında varsayılanlarıyla döner.
/// </summary>
/// <param name="CompanyName">Marka adı boşsa müşteriye gösterilen ad.</param>
/// <param name="OrderStatusSettings">İade talebinde sitedeki siparişin geçeceği durumlar, kullanılan her site için.</param>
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
    IReadOnlyList<WmsReturnClaimOrderStatusSettingResponse> OrderStatusSettings);

/// <summary>Ekranın bütün alanları birlikte kaydedilir; boş metin varsayılana döner.</summary>
/// <param name="OrderStatusSettings">Site bazındaki sipariş durumu ayarları; null ise dokunulmaz.</param>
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
    IReadOnlyList<SaveWmsReturnClaimOrderStatusSettingRequest>? OrderStatusSettings = null);

/// <summary>İade talebi SMS metinleri; {claimNumber}, {orderNumber}, {brandName}, {note} ve {cargoCode} yer tutucularını taşır.</summary>
public sealed record WmsReturnClaimSmsTemplatesDto(string? Created, string? Approved, string? Rejected);
