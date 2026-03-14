using System;

namespace Application.DTOs.AiSetting;

public record AiSettingResponse(
    Guid Id,
    string SettingDescription,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiSettingRequest(
    string SettingDescription);

public record UpdateAiSettingRequest(
    string SettingDescription,
    bool IsBlocked);
