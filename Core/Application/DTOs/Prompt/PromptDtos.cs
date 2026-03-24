using System;

namespace Application.DTOs.Prompt;

public record PromptResponse(
    Guid Id,
    Guid? PromtTypeId,
    string PromptText,
    string? ShortDescription,
    int Order,
    bool IsFirst,
    Guid? UserId,
    Guid? CompanyId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePromptRequest(
    Guid? PromtTypeId,
    string PromptText,
    string? ShortDescription,
    int Order,
    bool IsFirst,
    Guid? UserId,
    Guid? CompanyId);

public record UpdatePromptRequest(
    Guid? PromtTypeId,
    string PromptText,
    string? ShortDescription,
    int Order,
    bool IsFirst,
    Guid? UserId,
    Guid? CompanyId);
