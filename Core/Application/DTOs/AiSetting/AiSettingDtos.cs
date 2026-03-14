using System;

namespace Application.DTOs.AiSetting;

public record AiSettingResponse(
    Guid Id,
    string SettingDescription,
    string? Definition,
    string? Value,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiSettingRequest(
    string SettingDescription,
    string? Definition,
    string? Value);

public record UpdateAiSettingRequest(
    string SettingDescription,
    string? Definition,
    string? Value,
    bool IsBlocked);
