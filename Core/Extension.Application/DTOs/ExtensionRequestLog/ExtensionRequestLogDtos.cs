using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.ExtensionRequestLog;

// ══════════════════════════════════════
//  LOG
// ══════════════════════════════════════

/// <summary>
/// Extension istek logu detayı (request/response JSON dahil).
/// </summary>
public record ExtensionRequestLogResponse(
    Guid Id,
    Guid CompanyId,
    Guid? UserId,
    Guid? ConversationId,
    string ProviderCode,
    string ToolName,
    string? RequestJson,
    string? ResponseJson,
    bool IsSuccess,
    string? ErrorMessage,
    int? RowCount,
    long? DurationMs,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>
/// Liste görünümü için özet; büyük request/response JSON'larını taşımaz.
/// </summary>
public record ExtensionRequestLogSummaryResponse(
    Guid Id,
    Guid CompanyId,
    Guid? UserId,
    Guid? ConversationId,
    string ProviderCode,
    string ToolName,
    bool IsSuccess,
    string? ErrorMessage,
    int? RowCount,
    long? DurationMs,
    DateTime CreatedDate);

/// <summary>
/// Filtreler opsiyoneldir; SearchTerm tool adı ve hata mesajında aranır. Sıralama en yeni kayıt önce.
/// </summary>
public record ExtensionRequestLogPagedRequest(
    Guid? CompanyId = null,
    string? ProviderCode = null,
    string? ToolName = null,
    bool? IsSuccess = null,
    Guid? ConversationId = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? SearchTerm = null,
    int PageNumber = 1,
    int PageSize = 20);

// ══════════════════════════════════════
//  REPORT
// ══════════════════════════════════════

public record ExtensionReportFilterRequest(
    Guid? CompanyId,
    DateTime? StartDate,
    DateTime? EndDate,
    string? ProviderCode);

/// <summary>
/// Extension kullanım raporu: toplamlar ve sağlayıcı/tool/gün kırılımında çağrı, hata ve süre.
/// SuccessRate yüzde (0-100), süreler milisaniyedir.
/// </summary>
public record ExtensionUsageReportResponse(
    int TotalRequests,
    int SuccessfulRequests,
    int FailedRequests,
    decimal SuccessRate,
    decimal AverageDurationMs,
    List<ExtensionUsageByProviderResponse> UsageByProvider,
    List<ExtensionUsageByToolResponse> UsageByTool,
    List<ExtensionUsageByDayResponse> UsageByDay);

public record ExtensionUsageByProviderResponse(
    string ProviderCode,
    int RequestCount,
    int FailedCount,
    decimal SuccessRate,
    decimal AverageDurationMs);

/// <summary>
/// SampleErrorMessage, bu tool'un hata mesajlarından biridir (hata yoksa null).
/// </summary>
public record ExtensionUsageByToolResponse(
    string ProviderCode,
    string ToolName,
    int RequestCount,
    int FailedCount,
    decimal SuccessRate,
    decimal AverageDurationMs,
    string? SampleErrorMessage);

public record ExtensionUsageByDayResponse(
    DateOnly Date,
    int RequestCount,
    int FailedCount);
