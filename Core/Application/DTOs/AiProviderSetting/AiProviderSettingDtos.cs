using System;

namespace Application.DTOs.AiProviderSetting;

public record AiProviderSettingResponse(
    Guid Id,
    Guid AiProviderId,
    Guid SettingId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiProviderSettingRequest(
    Guid AiProviderId,
    Guid SettingId);

public record UpdateAiProviderSettingRequest(
    Guid AiProviderId,
    Guid SettingId);
