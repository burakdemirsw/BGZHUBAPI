using System;
using System.Collections.Generic;
using System.Globalization;

namespace Application.DTOs.Company;

// ══════════════════════════════════════════════════════════════════════════════
// KATEGORİLER
// ══════════════════════════════════════════════════════════════════════════════

public record CompanySettingCategoryResponse(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive,
    int DefinitionCount,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCompanySettingCategoryRequest(
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive = true);

/// <summary>Kod güncellenmez: ayar tanımları kategoriye koddan FK verir.</summary>
public record UpdateCompanySettingCategoryRequest(
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive);

// ══════════════════════════════════════════════════════════════════════════════
// TANIMLAR
// ══════════════════════════════════════════════════════════════════════════════

public record CompanySettingDefinitionResponse(
    Guid Id,
    string Key,
    string CategoryCode,
    string CategoryName,
    string DisplayName,
    string? Description,
    string DataType,
    string InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    string? MinValue,
    string? MaxValue,
    int SortOrder,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary><see cref="InputType"/> boşsa veri tipinden türetilir (number, switch, time, text).</summary>
public record CreateCompanySettingDefinitionRequest(
    string Key,
    string CategoryCode,
    string DisplayName,
    string? Description,
    string DataType,
    string? InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    string? MinValue,
    string? MaxValue,
    int SortOrder,
    bool IsActive = true);

/// <summary>Anahtar ve veri tipi güncellenmez: şirketlerin kayıtlı değerleri bu tipe göre doğrulanmıştır.</summary>
public record UpdateCompanySettingDefinitionRequest(
    string CategoryCode,
    string DisplayName,
    string? Description,
    string? InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    string? MinValue,
    string? MaxValue,
    int SortOrder,
    bool IsActive);

// ══════════════════════════════════════════════════════════════════════════════
// ŞİRKET DEĞERLERİ
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>Şirketin ayar ekranı: aktif kategoriler ve içlerindeki aktif ayarlar, şirket değeriyle birlikte.</summary>
public record CompanySettingsResponse(
    Guid CompanyId,
    List<CompanySettingGroupResponse> Categories);

public record CompanySettingGroupResponse(
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    List<CompanySettingFieldResponse> Settings);

/// <summary>
/// <see cref="Value"/> şirketin kaydettiği değerdir (yoksa null); <see cref="EffectiveValue"/> değer yoksa tanımın
/// varsayılanıdır, runtime bu değeri kullanır.
/// </summary>
public record CompanySettingFieldResponse(
    Guid DefinitionId,
    string Key,
    string DisplayName,
    string? Description,
    string DataType,
    string InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    string? MinValue,
    string? MaxValue,
    int SortOrder,
    string? Value,
    string? EffectiveValue,
    DateTime? UpdatedDate);

/// <summary>Yalnızca gönderilen anahtarlar değişir. Boş değer şirket değerini siler (tanımın varsayılanına döner).</summary>
public record UpdateCompanySettingsRequest(List<CompanySettingValueRequest> Settings);

public record CompanySettingValueRequest(string Key, string? Value);

/// <summary>
/// Bir şirketin aktif ayarlarının geçerli değerleri (şirket değeri → tanımın varsayılanı). Değerler saklandığı
/// normalize biçimdedir; okuyucular tipli yardımcıları kullanır.
/// </summary>
public sealed record CompanySettingValues(IReadOnlyDictionary<string, string> Values)
{
    public string? GetString(string key) => Values.TryGetValue(key, out var value) ? value : null;

    public int GetInt(string key, int fallback) =>
        int.TryParse(GetString(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;

    public bool GetBool(string key, bool fallback = false) =>
        bool.TryParse(GetString(key), out var value) ? value : fallback;

    public TimeSpan? GetTime(string key) =>
        TimeSpan.TryParseExact(GetString(key), @"hh\:mm", CultureInfo.InvariantCulture, out var value) ? value : null;
}
