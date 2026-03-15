using System;

namespace Application.DTOs.PromptAiAssistant;

public record PromptAiAssistantResponse(
    Guid Id,
    Guid PromptId,
    Guid AiAssistantId,
    int Order,
    bool IsFirst,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePromptAiAssistantRequest(
    Guid PromptId,
    Guid AiAssistantId,
    int Order,
    bool IsFirst);

public record UpdatePromptAiAssistantRequest(
    Guid PromptId,
    Guid AiAssistantId,
    int Order,
    bool IsFirst);
