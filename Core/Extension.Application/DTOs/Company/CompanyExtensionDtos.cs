using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Company;

/// <param name="TypeCodes">Bağlantı tiplerinin kodları (dbo.ExtensionTypes), tip sırasıyla.</param>
public record ExtensionDefinitionResponse(
    Guid Id,
    string Code,
    string Name,
    string CategoryCode,
    string? CategoryName,
    string? PhotoUrl,
    string? Mention,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    IReadOnlyList<string> TypeCodes);

/// <param name="TypeCodes">Bağlantı tipleri; boşsa eklenti tipsiz açılır.</param>
public record CreateExtensionDefinitionRequest(
    string Code,
    string Name,
    string CategoryCode,
    string? PhotoUrl,
    string? Mention = null,
    bool IsActive = true,
    IReadOnlyList<string>? TypeCodes = null);

/// <param name="TypeCodes">Bağlantı tipleri; gönderilmezse (null) kayıttaki tipler korunur, boş liste hepsini kaldırır.</param>
public record UpdateExtensionDefinitionRequest(

    string Name,
    string CategoryCode,
    string? PhotoUrl,
    bool IsActive,
    string? Mention = null,
    IReadOnlyList<string>? TypeCodes = null);

public record CompanyExtensionResponse(
    Guid Id,
    Guid CompanyId,
    Guid ExtensionId,
    string ExtensionCode,
    string ExtensionName,
    bool IsEnabled,
    int Priority,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    bool IsChatEnabled = true);

/// <param name="IsChatEnabled">AI Sohbet'te kullanılsın mı; boşsa evet.</param>
public record CreateCompanyExtensionRequest(
    Guid CompanyId,
    Guid ExtensionId,
    bool IsEnabled,
    int Priority,
    bool? IsChatEnabled = null);

/// <param name="IsChatEnabled">AI Sohbet'te kullanılsın mı; boşsa kayıtlı değer korunur.</param>
public record UpdateCompanyExtensionRequest(
    bool IsEnabled,
    int Priority,
    bool? IsChatEnabled = null);

/// <summary>
/// Şifre tipindeki (InputType = password) ayar değerleri ekrana bu metinle döner; güncellemede bu metin gelirse kayıtlı
/// değer korunur (ekran değeri değiştirmeden kaydederse anahtar silinmesin).
/// </summary>
public static class CompanyExtensionSettingValues
{
    public const string Masked = "********";
}

public record CompanyExtensionSettingResponse(
    Guid Id,
    Guid CompanyId,
    Guid ExtensionId,
    string Key,
    string Value,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCompanyExtensionSettingRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string Key,
    string Value);

public record UpdateCompanyExtensionSettingRequest(
    string Value);

public record CompanyExtensionDetailResponse(
    CompanyExtensionResponse Extension,
    List<CompanyExtensionSettingResponse> Settings);

public record ExtensionSettingDefinitionResponse(
    Guid Id,
    Guid ExtensionId,
    string Key,
    string CategoryCode,
    string? CategoryName,
    string DisplayName,
    string InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    int SortOrder,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateExtensionSettingDefinitionRequest(
    Guid ExtensionId,
    string Key,
    string DisplayName,
    string InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    int SortOrder,
    bool IsActive = true,
    string? CategoryCode = null);

public record UpdateExtensionSettingDefinitionRequest(
     string Key,
    string DisplayName,
    string InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    int SortOrder,
    bool IsActive,
    string? CategoryCode = null);
