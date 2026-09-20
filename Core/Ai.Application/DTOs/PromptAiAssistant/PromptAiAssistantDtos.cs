using System;

namespace Ai.Application.DTOs.PromptAiAssistant;

public record PromptAiAssistantResponse(
    Guid Id,
    Guid PromptId,
    Guid AiAssistantId,
    int Order,
    bool IsFirst,
    Guid? UserId,
    Guid? CompanyId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePromptAiAssistantRequest(
    Guid PromptId,
    Guid AiAssistantId,
    int Order,
    bool IsFirst,
    Guid? UserId,
    Guid? CompanyId);

public record UpdatePromptAiAssistantRequest(
    Guid PromptId,
    Guid AiAssistantId,
    int Order,
    bool IsFirst,
    Guid? UserId,
    Guid? CompanyId);
