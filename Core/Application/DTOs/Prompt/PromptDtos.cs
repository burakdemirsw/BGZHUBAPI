using System;

namespace Application.DTOs.Prompt;

public record PromptResponse(
    Guid Id,
    Guid AiAssistantId,
    int Order,
    bool IsFirst,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePromptRequest(
    Guid AiAssistantId,
    int Order,
    bool IsFirst);

public record UpdatePromptRequest(
    Guid AiAssistantId,
    int Order,
    bool IsFirst);
