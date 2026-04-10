using System;

namespace Application.DTOs.Integration;

// ══════════════════════════════════════
//  INTEGRATION
// ══════════════════════════════════════

public record IntegrationResponse(
    Guid Id,
    string IntegrationDescription,
    string? PhotoUrl,
    Guid? IntegrationTypeId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>
/// Integration detaylı response - IntegrationType bilgileri dahil.
/// </summary>
public record IntegrationDetailResponse(
    Guid Id,
    string IntegrationDescription,
    string? PhotoUrl,
    Guid? IntegrationTypeId,
    string? IntegrationTypeCode,
    string? IntegrationTypeName,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationRequest(
    string IntegrationDescription,
    string? PhotoUrl,
    Guid? IntegrationTypeId);

public record UpdateIntegrationRequest(
    string IntegrationDescription,
    string? PhotoUrl,
    Guid? IntegrationTypeId);

// ══════════════════════════════════════
//  INTEGRATION USER
// ══════════════════════════════════════

public record IntegrationUserResponse(
    Guid Id,
    Guid IntegrationId,
    Guid UserId,
    Guid? CompanyId,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>
/// Integration User detaylı response - kullanıcı ve integration bilgileri dahil.
/// </summary>
public record IntegrationUserDetailResponse(
    Guid Id,
    Guid IntegrationId,
    string? IntegrationDescription,
    string? IntegrationPhotoUrl,
    Guid UserId,
    string? UserName,
    string? UserLastName,
    string? UserEmail,
    Guid? CompanyId,
    string? CompanyName,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationUserRequest(
    Guid IntegrationId,
    Guid UserId,
    Guid? CompanyId);

public record UpdateIntegrationUserRequest(
    Guid IntegrationId,
    Guid UserId,
    Guid? CompanyId,
    bool IsBlocked);

public record DeleteIntegrationUserWithRelationsRequest(
    Guid Id,
    Guid CompanyId);

/// <summary>
/// CompanyId'ye göre IntegrationUser özet bilgisi - Integration bilgileri dahil.
/// </summary>
public record IntegrationUserSummaryResponse(
    Guid Id,
    string? PhotoUrl,
    string? IntegrationDescription);

// ══════════════════════════════════════
//  INTEGRATION PROPERTY
// ══════════════════════════════════════

public record IntegrationPropertyResponse(
    Guid Id,
    Guid UserId,
    Guid? IntegrationUserId,
    Guid CompanyId,
    string Key,
    string Value,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateIntegrationPropertyRequest(
    Guid UserId,
    Guid? IntegrationUserId,
    Guid CompanyId,
    string Key,
    string Value);

public record UpdateIntegrationPropertyRequest(
    Guid UserId,
    Guid? IntegrationUserId,
    Guid CompanyId,
    string Key,
    string Value,
    bool IsBlocked);

// ══════════════════════════════════════
//  TICIMAX BAĞLANTI
// ══════════════════════════════════════

/// <summary>
/// Ticimax entegrasyon bağlantı isteği.
/// IntegrationUser ve IntegrationProperties (Xml_Url, Web_Servis_Kodu, Alan_Adı) oluşturur.
/// </summary>
public record ConnectTicimaxRequest(
    Guid CompanyId,
    Guid UserId,
    Guid IntegrationId,
    string kargoId,
    string XmlUrl,
    string WebServisKodu,
    string Site);

public record UpdateTicimaxRequest(
    Guid CompanyId,
    Guid UserId,
    Guid IntegrationId,
    Guid IntegrationUserId,
    string kargoId,
    string XmlUrl,
    string WebServisKodu,
    string Site);

/// <summary>
/// Ticimax entegrasyon bağlantı sonucu.
/// </summary>
public record ConnectTicimaxResponse(
    Guid IntegrationUserId,
    Guid XmlUrlPropertyId,
    Guid WebServisKoduPropertyId,
    Guid AlanAdiPropertyId);

// ══════════════════════════════════════
//  TRENDYOL BAĞLANTI
// ══════════════════════════════════════

/// <summary>
/// Trendyol entegrasyon bağlantı isteği.
/// IntegrationUser, UserSocialMediaAccount, UserIntegrationUserSocialMediaAccount oluşturur.
/// IntegrationProperties olarak SupplierId, ApiKey, ApiSecret kaydeder.
/// SocialMediaAccount otomatik olarak "Trendyol" adıyla çözümlenir.
/// </summary>
public record ConnectTrendyolRequest(
    Guid CompanyId,
    Guid UserId,
    Guid IntegrationId,
    string SupplierId,
    string ApiKey,
    string ApiSecret);

/// <summary>
/// Trendyol entegrasyon bağlantı sonucu.
/// </summary>
public record ConnectTrendyolResponse(
    Guid IntegrationUserId,
    Guid UserSocialMediaAccountId,
    Guid UserIntegrationUserSocialMediaAccountId,
    Guid SupplierIdPropertyId,
    Guid ApiKeyPropertyId,
    Guid ApiSecretPropertyId);
