using System;

namespace Ai.Application.DTOs.AiModelSetting;

// ══════════════════════════════════════
//  AI MODEL SETTING DEFINITION
// ══════════════════════════════════════

public record AiModelSettingDefinitionResponse(
    Guid Id,
    Guid AiModelId,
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

public record CreateAiModelSettingDefinitionRequest(
    Guid AiModelId,
    string Key,
    string DisplayName,
    string InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    int SortOrder,
    bool IsActive = true);

public record UpdateAiModelSettingDefinitionRequest(
    string Key,
    string DisplayName,
    string InputType,
    bool IsRequired,
    string? Placeholder,
    string? DefaultValue,
    int SortOrder,
    bool IsActive);

// ══════════════════════════════════════
//  AI MODEL SETTING
// ══════════════════════════════════════

/// <summary>
/// Model ayar değeri; panelde gösterim için tanımın Key/DisplayName/InputType alanlarını da taşır.
/// </summary>
public record AiModelSettingResponse(
    Guid Id,
    Guid AiModelId,
    Guid AiModelSettingDefinitionId,
    string Key,
    string DisplayName,
    string InputType,
    string Value,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiModelSettingRequest(
    Guid AiModelId,
    Guid AiModelSettingDefinitionId,
    string Value);

public record UpdateAiModelSettingRequest(
    string Value);
