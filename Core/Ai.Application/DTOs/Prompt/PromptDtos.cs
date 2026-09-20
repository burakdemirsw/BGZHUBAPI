using System;

namespace Ai.Application.DTOs.Prompt;

public record PromptResponse(
    Guid Id,
    Guid? PromtTypeId,
    string PromptText,
    string? ShortDescription,
    int Order,
    bool IsFirst,
    Guid? UserId,
    Guid? CompanyId,
    Guid? IntegrationId,
    string? IntegrationDescription,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreatePromptRequest(
    Guid? PromtTypeId,
    string PromptText,
    string? ShortDescription,
    int Order,
    bool IsFirst,
    Guid? UserId,
    Guid? CompanyId,
    Guid? IntegrationId);

public record UpdatePromptRequest(
    Guid? PromtTypeId,
    string PromptText,
    string? ShortDescription,
    int Order,
    bool IsFirst,
    Guid? UserId,
    Guid? CompanyId,
    Guid? IntegrationId);
