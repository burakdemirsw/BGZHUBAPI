using System;

namespace Ai.Application.DTOs.AiProviderSetting;

// ══════════════════════════════════════
//  AI PROVIDER SETTING DEFINITION
// ══════════════════════════════════════

public record AiProviderSettingDefinitionResponse(
    Guid Id,
    Guid AiProviderId,
    string Key,
    string DisplayName,
    string InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    int SortOrder,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiProviderSettingDefinitionRequest(
    Guid AiProviderId,
    string Key,
    string DisplayName,
    string InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    int SortOrder,
    bool IsActive = true);

public record UpdateAiProviderSettingDefinitionRequest(
    string Key,
    string DisplayName,
    string InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    int SortOrder,
    bool IsActive);

// ══════════════════════════════════════
//  AI PROVIDER SETTING
// ══════════════════════════════════════

/// <summary>
/// Sağlayıcı ayar değeri; panelde gösterim için tanımın Key/DisplayName/InputType alanlarını da taşır.
/// </summary>
public record AiProviderSettingResponse(
    Guid Id,
    Guid AiProviderId,
    Guid AiProviderSettingDefinitionId,
    string Key,
    string DisplayName,
    string InputType,
    string Value,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiProviderSettingRequest(
    Guid AiProviderId,
    Guid AiProviderSettingDefinitionId,
    string Value);

public record UpdateAiProviderSettingRequest(
    string Value);
