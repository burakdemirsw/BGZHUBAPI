using System;
using System.Collections.Generic;

namespace Ai.Application.DTOs.AiRequestLog;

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

// ══════════════════════════════════════════════════════════════════════════════
// RAPOR DTO'LARI
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// AI kullanım raporu - günlük/haftalık/aylık özet.
/// </summary>
public record AiUsageReportResponse(
    int TotalRequests,
    int SuccessfulRequests,
    int FailedRequests,
    decimal SuccessRate,
    long TotalInputTokens,
    long TotalOutputTokens,
    long TotalTokens,
    decimal TotalCostUsd,
    decimal AverageDurationMs,
    List<AiUsageByModelResponse> UsageByModel,
    List<AiUsageByDayResponse> UsageByDay);

/// <summary>
/// Model bazlı kullanım detayı.
/// </summary>
public record AiUsageByModelResponse(
    string Model,
    int RequestCount,
    long TotalTokens,
    decimal TotalCostUsd);

/// <summary>
/// Günlük kullanım detayı.
/// </summary>
public record AiUsageByDayResponse(
    DateOnly Date,
    int RequestCount,
    long TotalTokens,
    decimal TotalCostUsd);

/// <summary>
/// AI hata raporu.
/// </summary>
public record AiErrorReportResponse(
    int TotalErrors,
    List<AiErrorByStatusCodeResponse> ErrorsByStatusCode,
    List<AiErrorDetailResponse> RecentErrors);

/// <summary>
/// Status code bazlı hata özeti.
/// </summary>
public record AiErrorByStatusCodeResponse(
    int? StatusCode,
    int Count,
    string? SampleErrorMessage);

/// <summary>
/// Hata detayı.
/// </summary>
public record AiErrorDetailResponse(
    Guid Id,
    Guid? ConversationId,
    string? Model,
    int? StatusCode,
    string? ErrorMessage,
    DateTime CreatedDate);

/// <summary>
/// AI maliyet raporu.
/// </summary>
public record AiCostReportResponse(
    decimal TotalCostUsd,
    decimal AverageCostPerRequest,
    decimal AverageCostPerThousandTokens,
    List<AiCostByModelResponse> CostByModel,
    List<AiCostByDayResponse> CostByDay);

/// <summary>
/// Model bazlı maliyet detayı.
/// </summary>
public record AiCostByModelResponse(
    string Model,
    int RequestCount,
    long TotalTokens,
    decimal TotalCostUsd,
    decimal CostPerThousandTokens);

/// <summary>
/// Günlük maliyet detayı.
/// </summary>
public record AiCostByDayResponse(
    DateOnly Date,
    int RequestCount,
    long TotalTokens,
    decimal TotalCostUsd);

/// <summary>
/// Rapor filtre parametreleri.
/// </summary>
public record AiReportFilterRequest(
    Guid? CompanyId,
    DateTime? StartDate,
    DateTime? EndDate,
    string? Model);
