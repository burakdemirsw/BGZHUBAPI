using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Company;

/// <param name="TypeCodes">Bağlantı tiplerinin kodları (dbo.ExtensionTypes), tip sırasıyla.</param>
/// <param name="IsConnectionTestRequired">
/// Eklentinin bağlantı testi var mı (ERP, web sitesi, pazaryeri). Şirkette henüz açılmamış eklentide de bilinsin diye
/// tanımda da döner; şirket kaydındaki aynı alanla aynıdır.
/// </param>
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
    IReadOnlyList<string> TypeCodes,
    bool IsConnectionTestRequired = false);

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

/// <summary>
/// Şirketin eklenti kaydı. Bağlantı testi alanları: <c>IsConnectionTestRequired</c> eklentinin testi var mı (ERP, web
/// sitesi, pazaryeri); <c>IsConnectionTestPassed</c> son testin sonucu (null: test edilmedi ya da bağlantı bilgisi testten
/// sonra değişti); <c>IsLegacyConnection</c> test gelmeden önce kullanımda olan kayıt (test edilene kadar hazır sayılır);
/// <c>IsReady</c> eklentiden veri çekilebilir mi.
/// </summary>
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
    bool IsChatEnabled = true,
    bool IsConnectionTestRequired = false,
    bool? IsConnectionTestPassed = null,
    DateTime? ConnectionTestDate = null,
    string? ConnectionTestMessage = null,
    bool IsLegacyConnection = false,
    bool IsReady = true);

/// <summary>Şirketin kayıtlı bağlantı bilgileriyle sağlayıcıya küçük bir okuma isteği atar; sonuç kayda yazılır.</summary>
public record TestCompanyExtensionConnectionRequest(
    Guid CompanyId,
    Guid ExtensionId);

/// <summary>
/// Bağlantı testinin sonucu. <c>Message</c> müşterinin okuyacağı metindir (başarıda kısa özet, hatada nedeni);
/// <c>IsReady</c> test sonrası eklentiden veri çekilebilir mi.
/// </summary>
public record CompanyExtensionConnectionTestResponse(
    Guid ExtensionId,
    bool IsPassed,
    string Message,
    DateTime TestDate,
    bool IsReady);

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
