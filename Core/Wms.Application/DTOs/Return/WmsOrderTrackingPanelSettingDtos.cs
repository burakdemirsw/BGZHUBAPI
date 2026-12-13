using System;

namespace Wms.Application.DTOs.Return;

/// <summary>Müşteri paneli ayarlarının okunacağı şirket; kullanıcının erişimi serviste doğrulanır.</summary>
public sealed record WmsOrderTrackingPanelSettingsRequest(Guid CompanyId);

/// <summary>
/// Müşteri paneli ayar ekranı. Boş metin "ayarlanmadı" demektir: müşteri sayfası kendi metnini / rengini kullanır.
/// SMS metinleri geçerli hâliyle (şirket değeri → varsayılan), yanında varsayılanlarıyla döner.
/// </summary>
/// <param name="CompanyName">Marka adı boşsa müşteriye gösterilen ad.</param>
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
    WmsReturnClaimSmsTemplatesDto DefaultSmsTemplates);

/// <summary>Ekranın bütün alanları birlikte kaydedilir; boş metin varsayılana döner.</summary>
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
    WmsReturnClaimSmsTemplatesDto? SmsTemplates);

/// <summary>İade talebi SMS metinleri; {claimNumber}, {orderNumber}, {brandName} ve {note} yer tutucularını taşır.</summary>
public sealed record WmsReturnClaimSmsTemplatesDto(string? Created, string? Approved, string? Rejected);
