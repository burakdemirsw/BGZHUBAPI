using System;

namespace Application.DTOs.AiAssistant;

public record AiAssistantResponse(
    Guid Id,
    Guid ApplicationId,
    Guid UserId,
    string Name,
    string? Slug,
    string Provider,
    string Model,
    string SystemPrompt,
    decimal Temperature,
    decimal TopP,
    int? MaxOutputTokens,
    string? Meta,
    bool IsActive,
    bool IsVisible,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiAssistantRequest(
    Guid ApplicationId,
    Guid UserId,
    string Name,
    string? Slug,
    string Provider,
    string Model,
    string SystemPrompt,
    decimal Temperature,
    decimal TopP,
    int? MaxOutputTokens,
    string? Meta);

public record UpdateAiAssistantRequest(
    Guid ApplicationId,
    Guid UserId,
    string Name,
    string? Slug,
    string Provider,
    string Model,
    string SystemPrompt,
    decimal Temperature,
    decimal TopP,
    int? MaxOutputTokens,
    string? Meta,
    bool IsActive,
    bool IsVisible,
    bool IsBlocked);
