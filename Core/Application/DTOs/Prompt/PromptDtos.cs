using System;

namespace Application.DTOs.Prompt;

public record PromptResponse(
    Guid Id,
    string PromptText,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePromptRequest(
    string PromptText);

public record UpdatePromptRequest(
    string PromptText);
