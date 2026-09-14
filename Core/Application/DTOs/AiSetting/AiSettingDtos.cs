using System;

namespace Application.DTOs.AiSetting;

public record AiSettingResponse(
    Guid Id,
    Guid? AiModelId,
    string SettingDescription,
    string? Definition,
    string? Value,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiSettingRequest(
    Guid? AiModelId,
    string SettingDescription,
    string? Definition,
    string? Value);

public record UpdateAiSettingRequest(
    Guid? AiModelId,
    string SettingDescription,
    string? Definition,
    string? Value,
    bool IsBlocked);
