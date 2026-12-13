using System;
using System.Collections.Generic;
using System.Linq;

namespace Ai.Application.DTOs.AiRequestLog;

/// <summary>
/// AI istek logu yanıt modeli. Maliyet alanları yalnız Sistem Yöneticisi'ne dolu döner (<see cref="WithoutCosts"/>).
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
    DateTime UpdatedDate,
    string? Source,
    Guid? SourceRecordId,
    string? LocalCurrencyCode,
    decimal? ExchangeRate,
    decimal? LocalCost)
{
    /// <summary>Logun maliyetsiz hâli (Sistem Yöneticisi olmayan kullanıcıya dönen).</summary>
    public AiRequestLogResponse WithoutCosts() => this with { CostUsd = null, ExchangeRate = null, LocalCost = null };
}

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
    long? DurationMs,
    string? Source = null,
    Guid? SourceRecordId = null);

/// <summary>
/// GET AiRequestLogs/access — oturumdaki kullanıcı bütün şirketlerin loglarını görüp log silebilir mi (Sistem Yöneticisi).
/// </summary>
public record AiRequestLogAccessResponse(bool CanManage);

/// <summary>
/// AI istek logu liste yanıtı (özet bilgiler). Maliyet alanları yalnız Sistem Yöneticisi'ne dolu döner
/// (<see cref="WithoutCosts"/>).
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
    DateTime CreatedDate,
    string? Source,
    Guid? SourceRecordId,
    string? LocalCurrencyCode,
    decimal? LocalCost)
{
    /// <summary>Logun maliyetsiz hâli (Sistem Yöneticisi olmayan kullanıcıya dönen).</summary>
    public AiRequestLogSummaryResponse WithoutCosts() => this with { CostUsd = null, LocalCost = null };
}

// ══════════════════════════════════════════════════════════════════════════════
// RAPOR DTO'LARI
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// AI kullanım raporu - günlük/haftalık/aylık özet. Maliyet alanları yalnız Sistem Yöneticisi'ne dolu döner
/// (<see cref="WithoutCosts"/>).
/// </summary>
public record AiUsageReportResponse(
    int TotalRequests,
    int SuccessfulRequests,
    int FailedRequests,
    decimal SuccessRate,
    long TotalInputTokens,
    long TotalOutputTokens,
    long TotalTokens,
    decimal? TotalCostUsd,
    decimal AverageDurationMs,
    List<AiUsageByModelResponse> UsageByModel,
    List<AiUsageByDayResponse> UsageByDay,
    string LocalCurrencyCode,
    decimal? TotalLocalCost)
{
    /// <summary>Raporun maliyetsiz hâli (Sistem Yöneticisi olmayan kullanıcıya dönen).</summary>
    public AiUsageReportResponse WithoutCosts() => this with
    {
        TotalCostUsd = null,
        TotalLocalCost = null,
        UsageByModel = UsageByModel.Select(x => x with { TotalCostUsd = null, TotalLocalCost = null }).ToList(),
        UsageByDay = UsageByDay.Select(x => x with { TotalCostUsd = null, TotalLocalCost = null }).ToList()
    };
}

/// <summary>
/// Model bazlı kullanım detayı.
/// </summary>
public record AiUsageByModelResponse(
    string Model,
    int RequestCount,
    long TotalTokens,
    decimal? TotalCostUsd,
    decimal? TotalLocalCost);

/// <summary>
/// Günlük kullanım detayı.
/// </summary>
public record AiUsageByDayResponse(
    DateOnly Date,
    int RequestCount,
    long TotalTokens,
    decimal? TotalCostUsd,
    decimal? TotalLocalCost);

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
/// AI maliyet raporu. Maliyet alanları yalnız Sistem Yöneticisi'ne dolu döner (<see cref="WithoutCosts"/>).
/// </summary>
public record AiCostReportResponse(
    decimal? TotalCostUsd,
    decimal? AverageCostPerRequest,
    decimal? AverageCostPerThousandTokens,
    List<AiCostByModelResponse> CostByModel,
    List<AiCostByDayResponse> CostByDay,
    string LocalCurrencyCode,
    decimal? TotalLocalCost)
{
    /// <summary>
    /// Raporun maliyetsiz hâli (Sistem Yöneticisi olmayan kullanıcıya dönen): istek ve token sayıları kalır; modeller
    /// maliyet sırasını da belli etmesin diye istek sayısına göre sıralanır.
    /// </summary>
    public AiCostReportResponse WithoutCosts() => this with
    {
        TotalCostUsd = null,
        AverageCostPerRequest = null,
        AverageCostPerThousandTokens = null,
        TotalLocalCost = null,
        CostByModel = CostByModel
            .Select(x => x with { TotalCostUsd = null, CostPerThousandTokens = null, TotalLocalCost = null })
            .OrderByDescending(x => x.RequestCount)
            .ToList(),
        CostByDay = CostByDay.Select(x => x with { TotalCostUsd = null, TotalLocalCost = null }).ToList()
    };
}

/// <summary>
/// Model bazlı maliyet detayı.
/// </summary>
public record AiCostByModelResponse(
    string Model,
    int RequestCount,
    long TotalTokens,
    decimal? TotalCostUsd,
    decimal? CostPerThousandTokens,
    decimal? TotalLocalCost);

/// <summary>
/// Günlük maliyet detayı.
/// </summary>
public record AiCostByDayResponse(
    DateOnly Date,
    int RequestCount,
    long TotalTokens,
    decimal? TotalCostUsd,
    decimal? TotalLocalCost);

// Yerel para toplamları (TotalLocalCost) logda kayıtlı LocalCost'un toplamıdır, para birimi raporun LocalCurrencyCode'u
// ("TRY"): kuru henüz doldurulmamış log (EXCHANGE_RATE_SYNC saatte bir doldurur) bu toplama girmez.

/// <summary>
/// Rapor filtre parametreleri. Source: AiRequestSources değerlerinden biri (boşsa hepsi).
/// </summary>
public record AiReportFilterRequest(
    Guid? CompanyId,
    DateTime? StartDate,
    DateTime? EndDate,
    string? Model,
    string? Source = null);
