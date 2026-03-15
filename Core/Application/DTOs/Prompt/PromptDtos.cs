using System;

namespace Application.DTOs.Prompt;

public record PromptResponse(
    Guid Id,
    string PromptText,
    int Order,
    bool IsFirst,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePromptRequest(
    string PromptText,
    int Order,
    bool IsFirst);

public record UpdatePromptRequest(
    string PromptText,
    int Order,
    bool IsFirst);
