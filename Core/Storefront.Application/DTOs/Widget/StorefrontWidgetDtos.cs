using System;
using System.Collections.Generic;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Şirketin site chatbotu ayarı. Sohbetin modeli burada değil, uygulamanın AI Ayarları'ndadır (dbo.AiAppModelSettings).
/// </summary>
public record StorefrontWidgetResponse(
    Guid Id,
    Guid CompanyExtensionId,
    string PublicKey,
    IReadOnlyList<string> AllowedDomains,
    string Position,
    string Title,
    string? WelcomeMessage,
    string? AccentColor,
    bool IsPhoneVerificationEnabled,
    string? BankTransferInfo,
    int? ShippingCompanyExternalId,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    bool IsPhoneRequiredBeforeChat,
    string? LauncherText);

/// <summary>Widget'ın bağlanabileceği e-ticaret eklentisi.</summary>
public record StorefrontSourceOptionResponse(
    Guid CompanyExtensionId,
    string Code,
    string Name,
    bool IsEnabled);

/// <summary>
/// Ayar ekranının ilk yüklemesi: kayıtlı widget (yoksa null), seçilebilecek eklentiler, ürün dizininin durumu (widget
/// yoksa null).
/// </summary>
public record StorefrontWidgetPageResponse(
    StorefrontWidgetResponse? Widget,
    IReadOnlyList<StorefrontSourceOptionResponse> Sources,
    StorefrontCatalogStatusResponse? Catalog);

/// <summary>
/// Widget ayarını kaydeder (yoksa açar, varsa günceller). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// AllowedDomains: "www.ornek.com", "https://ornek.com/" gibi yazımlar alan adına çevrilir.
/// IsPhoneRequiredBeforeChat verilmezse kayıtlı değer korunur (yeni widget'ta açık). LauncherText: sohbet düğmesinin
/// yanında çıkan balonun yazısı (en fazla 80 karakter; boşsa balon çıkmaz).
/// </summary>
public record SaveStorefrontWidgetRequest(
    Guid CompanyExtensionId,
    IReadOnlyList<string> AllowedDomains,
    string Position,
    string Title,
    string? WelcomeMessage,
    string? AccentColor,
    bool IsPhoneVerificationEnabled,
    string? BankTransferInfo,
    int? ShippingCompanyExternalId,
    bool IsActive,
    bool? IsPhoneRequiredBeforeChat = null,
    string? LauncherText = null);
