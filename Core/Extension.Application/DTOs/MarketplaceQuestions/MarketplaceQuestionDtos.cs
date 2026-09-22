using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.MarketplaceQuestions;

// ══════════════════════════════════════════════════════════════
// Sağlayıcıdan bağımsız aktarım modeli (adaptörler üretir)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// Adaptörün sağlayıcı sorusunu çevirdiği ortak model. <see cref="PayloadJson"/> yalnızca değişiklik
/// özeti (hash) için kullanılır, veritabanına yazılmaz.
/// </summary>
public sealed record MarketplaceQuestionImport(
    string ExternalQuestionId,
    string QuestionText,
    string? SourceStatus,
    DateTime QuestionDate,
    string PayloadJson)
{
    public string? Subject { get; init; }
    public string? CustomerName { get; init; }
    public string? ExternalCustomerId { get; init; }
    public string? ProductName { get; init; }
    public string? ProductCode { get; init; }
    public string? Barcode { get; init; }
    public string? ProductUrl { get; init; }
    public string? ImageUrl { get; init; }
    public string? OrderNumber { get; init; }
    public bool? IsPublic { get; init; }
    public DateTime? ExpireDate { get; init; }
    public DateTime? SourceLastModifiedDate { get; init; }
    public List<MarketplaceQuestionAnswerImport> Answers { get; init; } = [];
}

public sealed record MarketplaceQuestionAnswerImport(
    string? ExternalAnswerId,
    string AnswerText,
    DateTime? AnswerDate,
    bool IsRejected = false,
    string? RejectReason = null);

public sealed record MarketplaceQuestionSourcePage(
    IReadOnlyList<MarketplaceQuestionImport> Questions,
    bool HasMore);

// ══════════════════════════════════════════════════════════════
// Senkron
// ══════════════════════════════════════════════════════════════

/// <summary>
/// Şirketin pazaryeri sorularını çekme isteği. ProviderCode boşsa şirketin soru desteği olan tüm aktif
/// pazaryerleri taranır. Tarih verilmezse senkron durumundaki kaldığı yerden devam edilir.
/// </summary>
public sealed record MarketplaceQuestionSyncRequest(
    Guid CompanyId,
    string? ProviderCode = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>Tek şirket + pazaryeri için tarama sonucu.</summary>
public sealed record MarketplaceQuestionSyncResult(
    Guid CompanyId,
    Guid CompanyExtensionId,
    string ProviderCode,
    DateTime WindowStart,
    DateTime WindowEnd,
    int FetchedCount,
    int CreatedCount,
    int UpdatedCount,
    int FailedCount,
    bool IsSuccess,
    string? ErrorMessage);

/// <param name="IsCompanyAutoSyncEnabled">Şirketin extension ayarında (Otomasyon) otomatik çekim açık mı; kapalıysa arka plan işi bu hedefi taramaz.</param>
public sealed record MarketplaceQuestionSyncStateResponse(
    Guid Id,
    Guid CompanyId,
    Guid CompanyExtensionId,
    Guid ExtensionId,
    string ProviderCode,
    bool IsEnabled,
    int SyncIntervalMinutes,
    DateTime? LastSyncedDate,
    DateTime? LastRunDate,
    DateTime NextRunDate,
    byte? LastRunStatus,
    string? LastErrorMessage,
    int LastFetchedCount,
    int LastCreatedCount,
    int LastUpdatedCount,
    int ConsecutiveFailureCount,
    bool IsCompanyAutoSyncEnabled);

/// <summary>
/// Soru aktarımı desteklenen sağlayıcı (adaptörü olan extension). Şirket verilmişse <see cref="CompanyExtensionId"/>
/// şirketin bu extension kaydıdır (yoksa null); <see cref="IsCompanyEnabled"/> şirkette aktif ve aktarılabilir mi.
/// </summary>
public sealed record MarketplaceQuestionProviderResponse(
    Guid ExtensionId,
    string ProviderCode,
    string ProviderName,
    string? ProviderPhotoUrl,
    Guid? CompanyExtensionId,
    bool IsCompanyEnabled);

/// <summary>Şirket + pazaryeri senkronunu açar/kapatır, çalışma aralığını değiştirir.</summary>
public sealed record UpdateMarketplaceQuestionSyncStateRequest(
    bool IsEnabled,
    int? SyncIntervalMinutes = null);

// ══════════════════════════════════════════════════════════════
// Listeleme / detay
// ══════════════════════════════════════════════════════════════

/// <summary>Şirketin sorularını sayfalı listeleme isteği; en yeni soru başa gelir.</summary>
public sealed record MarketplaceQuestionListRequest(
    Guid CompanyId,
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? ProviderCode = null,
    string? StatusCode = null,
    bool? IsOpen = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>Şirketin soru aktarılan pazaryeri; açık = durumu IsOpen olan (cevap bekleyen) sorular.</summary>
public sealed record MarketplaceQuestionPlatformResponse(
    Guid CompanyExtensionId,
    Guid ExtensionId,
    string ProviderCode,
    string ProviderName,
    string? ProviderPhotoUrl,
    bool IsEnabled,
    int OpenCount,
    int TotalCount);

/// <summary>Soru ekranının platform paneli: tüm platformların toplamı + platform bazında sayılar.</summary>
public sealed record MarketplaceQuestionPlatformSummaryResponse(
    int OpenCount,
    int TotalCount,
    List<MarketplaceQuestionPlatformResponse> Platforms);

public sealed record MarketplaceQuestionListItemResponse(
    Guid Id,
    Guid CompanyExtensionId,
    string ProviderCode,
    string ProviderName,
    string? ProviderPhotoUrl,
    string ExternalQuestionId,
    string QuestionText,
    string? StatusCode,
    string? StatusName,
    string? SourceStatus,
    bool IsOpen,
    string? CustomerName,
    string? ProductName,
    string? ProductCode,
    string? ImageUrl,
    DateTime QuestionDate,
    DateTime? ExpireDate,
    int AnswerCount);

public sealed record MarketplaceQuestionDetailResponse(
    Guid Id,
    Guid CompanyId,
    Guid CompanyExtensionId,
    string ProviderCode,
    string ProviderName,
    string? ProviderPhotoUrl,
    string ExternalQuestionId,
    string QuestionText,
    string? Subject,
    string? StatusCode,
    string? StatusName,
    string? SourceStatus,
    bool IsOpen,
    string? CustomerName,
    string? ExternalCustomerId,
    string? ProductName,
    string? ProductCode,
    string? Barcode,
    string? ProductUrl,
    string? ImageUrl,
    string? OrderNumber,
    bool? IsPublic,
    DateTime QuestionDate,
    DateTime? ExpireDate,
    DateTime? SourceLastModifiedDate,
    DateTime LastSyncedDate,
    List<MarketplaceQuestionAnswerResponse> Answers);

public sealed record MarketplaceQuestionAnswerResponse(
    Guid Id,
    string? ExternalAnswerId,
    string AnswerText,
    DateTime? AnswerDate,
    bool IsRejected,
    string? RejectReason,
    Guid? AnsweredByUserId);

public sealed record MarketplaceQuestionStatusResponse(
    string Code,
    string Name,
    bool IsOpen,
    int SortOrder);
