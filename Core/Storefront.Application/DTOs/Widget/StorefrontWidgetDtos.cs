using System;
using System.Collections.Generic;
using Storefront.Application.DTOs.Catalog;

namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Şirketin site chatbotu ayarı. AiProviderId / AiModelId boşsa sohbet şirketin varsayılan AI asistanının
/// sağlayıcısını ve modelini kullanır.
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
    Guid? AiProviderId,
    Guid? AiModelId,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Widget'ın bağlanabileceği e-ticaret eklentisi.</summary>
public record StorefrontSourceOptionResponse(
    Guid CompanyExtensionId,
    string Code,
    string Name,
    bool IsEnabled);

/// <summary>Seçilebilecek AI sağlayıcısı ve aktif modelleri (öncelik sırasıyla).</summary>
public record StorefrontAiProviderOptionResponse(
    Guid Id,
    string Name,
    IReadOnlyList<StorefrontAiModelOptionResponse> Models);

/// <summary>AI modeli.</summary>
public record StorefrontAiModelOptionResponse(Guid Id, string ModelCode);

/// <summary>
/// Ayar ekranının ilk yüklemesi: kayıtlı widget (yoksa null), seçilebilecek eklentiler ve AI sağlayıcıları,
/// ürün dizininin durumu (widget yoksa null).
/// </summary>
public record StorefrontWidgetPageResponse(
    StorefrontWidgetResponse? Widget,
    IReadOnlyList<StorefrontSourceOptionResponse> Sources,
    IReadOnlyList<StorefrontAiProviderOptionResponse> AiProviders,
    StorefrontCatalogStatusResponse? Catalog);

/// <summary>
/// Widget ayarını kaydeder (yoksa açar, varsa günceller). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// AllowedDomains: "www.ornek.com", "https://ornek.com/" gibi yazımlar alan adına çevrilir.
/// AiModelId yalnız AiProviderId ile birlikte verilir.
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
    Guid? AiProviderId,
    Guid? AiModelId,
    bool IsActive);
