using System;

namespace Extension.Application.DTOs.BackgroundJobExtensionSettings;

/// <summary>İş parametresi ↔ extension ayar tanımı bağı.</summary>
public sealed record BackgroundJobExtensionSettingResponse(
    Guid Id,
    Guid BackgroundJobSettingDefinitionId,
    string JobCode,
    string JobSettingKey,
    Guid ExtensionSettingDefinitionId,
    Guid ExtensionId,
    string ExtensionCode,
    string ExtensionSettingKey,
    string ExtensionSettingDisplayName,
    string ExtensionSettingCategoryCode,
    string? ExtensionSettingDefaultValue);

/// <summary>İş parametresini bir extension ayar tanımına bağlar (Id ile).</summary>
public sealed record CreateBackgroundJobExtensionSettingRequest(Guid ExtensionSettingDefinitionId);

/// <summary>Şirket bazında değeri çözülecek hedef (şirketin bir extension kaydı).</summary>
public sealed record CompanyExtensionTarget(Guid CompanyExtensionId, Guid CompanyId, Guid ExtensionId);
