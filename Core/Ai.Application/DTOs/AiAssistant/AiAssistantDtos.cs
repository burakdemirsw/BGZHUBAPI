using System;

namespace Ai.Application.DTOs.AiAssistant;

public record AiAssistantResponse(
    Guid Id,
    Guid UserId,
    Guid CompanyId,
    string Name,
    int Order,
    Guid AiProviderId,
    Guid AiModelId,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiAssistantRequest(
    Guid UserId,
    Guid CompanyId,
    string Name,
    int Order,
    Guid AiProviderId,
    Guid AiModelId);

public record UpdateAiAssistantRequest(
    Guid UserId,
    Guid CompanyId,
    string Name,
    int Order,
    Guid AiProviderId,
    Guid AiModelId,
    bool IsBlocked);

