using System;

namespace Application.DTOs.AiRequestLog;

/// <summary>
/// AI istek logu yanıt modeli.
/// </summary>
public record AiRequestLogResponse(
    Guid Id,
    Guid CompanyId,
    Guid? UserId,
    Guid? ConversationId,
    Guid? AssistantId,
    string? Endpoint,
    string? Model,
    string? RequestBody,
    string? ResponseBody,
    int? StatusCode,
    bool IsSuccess,
    string? ErrorMessage,
    int? InputTokens,
    int? OutputTokens,
    int? TotalTokens,
    decimal? CostUsd,
    long? DurationMs,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>
/// AI istek logu oluşturma isteği.
/// </summary>
public record CreateAiRequestLogRequest(
    Guid CompanyId,
    Guid? UserId,
    Guid? ConversationId,
    Guid? AssistantId,
    string? Endpoint,
    string? Model,
    string? RequestBody,
    string? ResponseBody,
    int? StatusCode,
    bool IsSuccess,
    string? ErrorMessage,
    int? InputTokens,
    int? OutputTokens,
    int? TotalTokens,
    decimal? CostUsd,
    long? DurationMs);

/// <summary>
/// AI istek logu liste yanıtı (özet bilgiler).
/// </summary>
public record AiRequestLogSummaryResponse(
    Guid Id,
    Guid CompanyId,
    Guid? UserId,
    Guid? ConversationId,
    Guid? AssistantId,
    string? Model,
    int? StatusCode,
    bool IsSuccess,
    string? ErrorMessage,
    int? TotalTokens,
    decimal? CostUsd,
    long? DurationMs,
    DateTime CreatedDate);
