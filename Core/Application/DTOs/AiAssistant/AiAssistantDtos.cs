using System;

namespace Application.DTOs.AiAssistant;

public record AiAssistantResponse(
    Guid Id,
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
