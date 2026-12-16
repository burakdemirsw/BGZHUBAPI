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

/// <summary>Şirketin sorularını sayfalı listeleme isteği; en yeni soru başa gelir (<see cref="SortBy"/> "deadline" ise son tarihi en yakın).</summary>
/// <param name="IsUrgent">Yalnız acil sorular (<see cref="MarketplaceQuestionUrgency"/>).</param>
/// <param name="ProductCode">Ürün kodu, tam eşleşme (ürün bazlı görünüm).</param>
/// <param name="ExternalCustomerId">Pazaryerindeki müşteri kimliği; müşterinin diğer soruları için <see cref="ProviderCode"/> ile birlikte verilir.</param>
/// <param name="ExcludeQuestionId">Listeden çıkarılacak soru (müşteri geçmişinde ekranda açık olan soru).</param>
/// <param name="SortBy">newest (varsayılan) ya da deadline: son tarihi olmayan soru, soru tarihinden 24 saat sonrasına göre sıralanır.</param>
/// <param name="AnswerSource">Reddedilmemiş cevabı bu kaynaktan olan sorular: app (uygulamadan, elle + AI destekli), manual,
/// ai_assisted, ai_auto, marketplace (<see cref="MarketplaceQuestionAnswerSources"/>); tanınmayan değer yok sayılır.</param>
/// <param name="HasTestDraft">Yalnız test modunda hazırlanıp gönderilmeyi bekleyen AI cevabı olan açık sorular.</param>
public sealed record MarketplaceQuestionListRequest(
    Guid CompanyId,
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? ProviderCode = null,
    string? StatusCode = null,
    bool? IsOpen = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    bool? IsUrgent = null,
    string? ProductCode = null,
    string? ExternalCustomerId = null,
    Guid? ExcludeQuestionId = null,
    string? SortBy = null,
    string? AnswerSource = null,
    bool? HasTestDraft = null);

/// <summary>
/// Acil soru: açık ve son tarihi 24 saat içinde dolacak; son tarihi tutulmayan pazaryerinde (Trendyol) 24 saatten uzun
/// süredir cevap bekleyen. Trendyol yayımlanmış bir cevaplama süresi vermediği için soruya tahmini son tarih yazılmaz
/// (son tarihi geçen soru cevaplanamaz sayılır); 24 saat, satıcı puanındaki cevap süresi hedefidir.
/// </summary>
public static class MarketplaceQuestionUrgency
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    public const string SortByDeadline = "deadline";
}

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
/// <param name="UrgentCount">Tüm platformlardaki acil soru sayısı (<see cref="MarketplaceQuestionUrgency"/>).</param>
/// <param name="TestDraftCount">Test modunda hazırlanıp gönderilmeyi bekleyen AI cevabı olan açık soru sayısı.</param>
public sealed record MarketplaceQuestionPlatformSummaryResponse(
    int OpenCount,
    int TotalCount,
    List<MarketplaceQuestionPlatformResponse> Platforms,
    int UrgentCount = 0,
    int TestDraftCount = 0);

/// <param name="AnswerSource">Son reddedilmemiş cevabın kaynağı (<see cref="MarketplaceQuestionAnswerSources"/>); cevap yoksa boş.</param>
/// <param name="AnsweredByName">O cevabı uygulamadan veren kullanıcının adı.</param>
/// <param name="HasTestDraft">Test modunda hazırlanıp gönderilmeyi bekleyen AI cevabı var.</param>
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
    int AnswerCount,
    string? AnswerSource = null,
    string? AnsweredByName = null,
    bool HasTestDraft = false);

/// <param name="ManualAnswerFooter">
/// Panelden gönderilen cevabın sonuna gönderilirken eklenecek şirket metni (Ayarlar → Cevaplama, elle yazılan cevaplara da
/// eklensin seçiliyse); yoksa boş. Cevap zaten bu metinle bitiyorsa eklenmez.
/// </param>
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
    List<MarketplaceQuestionAnswerResponse> Answers,
    MarketplaceQuestionAiDraftInfo? AiDraft = null,
    string? ManualAnswerFooter = null);

/// <param name="Source">Cevabın kaynağı (<see cref="MarketplaceQuestionAnswerSources"/>).</param>
/// <param name="IsAiDraftUnchanged">ai_assisted cevapta AI taslağı değiştirilmeden gönderildi.</param>
/// <param name="AnsweredByName">Uygulamadan cevaplayan kullanıcının adı.</param>
public sealed record MarketplaceQuestionAnswerResponse(
    Guid Id,
    string? ExternalAnswerId,
    string AnswerText,
    DateTime? AnswerDate,
    bool IsRejected,
    string? RejectReason,
    Guid? AnsweredByUserId,
    string Source = MarketplaceQuestionAnswerSources.Marketplace,
    bool IsAiDraftUnchanged = false,
    string? AnsweredByName = null);

public sealed record MarketplaceQuestionStatusResponse(
    string Code,
    string Name,
    bool IsOpen,
    int SortOrder);
