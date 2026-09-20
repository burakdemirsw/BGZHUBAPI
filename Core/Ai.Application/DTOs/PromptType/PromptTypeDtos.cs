using System;

namespace Ai.Application.DTOs.PromptType;

public record PromptTypeResponse(
    Guid Id,
    string Type,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePromptTypeRequest(
    string Type);

public record UpdatePromptTypeRequest(
    string Type,
    bool IsBlocked);
