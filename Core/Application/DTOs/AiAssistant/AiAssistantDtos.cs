using System;

namespace Application.DTOs.AiAssistant;

public record AiAssistantResponse(
    Guid Id,
    Guid UserId,
    string Name,
    Guid AiProviderId,
    Guid AiModelId,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiAssistantRequest(
    Guid UserId,
    string Name,
    Guid AiProviderId,
    Guid AiModelId);

public record UpdateAiAssistantRequest(
    Guid UserId,
    string Name,
    Guid AiProviderId,
    Guid AiModelId,
    bool IsBlocked);

