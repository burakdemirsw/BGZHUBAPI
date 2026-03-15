using System;

namespace Application.DTOs.Prompt;

public record PromptResponse(
    Guid Id,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePromptRequest();

public record UpdatePromptRequest();
