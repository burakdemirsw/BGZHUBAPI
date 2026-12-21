using System;
using System.Collections.Generic;

namespace Ai.Application.DTOs.AiRequestLog;

/// <summary>
/// Uygulama bazında AI kullanım raporu isteği. Tarihler gün olarak verilir (bitiş günü dahil); boşsa son 30 gün, en fazla
/// 366 gün. CompanyId yalnız Sistem Yöneticisi'nde dikkate alınır (boşsa bütün şirketler); diğer kullanıcılar her zaman
/// kendi şirketini görür.
/// </summary>
public record AiAppUsageReportRequest(
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    Guid? CompanyId = null);

/// <summary>
/// Kullanım toplamı. Maliyet alanları yalnız Sistem Yöneticisi'ne dolu gelir, diğer kullanıcılara null döner.
/// LocalCost: logda kayıtlı yerel para karşılığının toplamı (raporun LocalCurrencyCode'u). Credits: harcamanın AI kredisi
/// karşılığı (Kredi Ayarları'ndaki oranla, AiCreditCalculator.SpentCredits); herkese döner, maliyet sayılmaz.
/// </summary>
public record AiAppUsageTotals(
    int RequestCount,
    int FailedCount,
    long InputTokens,
    long OutputTokens,
    long TotalTokens,
    decimal? CostUsd,
    decimal? LocalCost,
    decimal Credits);

/// <summary>Uygulamanın içinde AI'ı kullanan ekran / iş (AiRequestSources).</summary>
public record AiAppUsageSourceResponse(string Source, AiAppUsageTotals Totals);

/// <summary>Bir uygulamanın kullanımı. AppCode: AiRequestSources.AppCodeOf (bilinmeyen kaynak "OTHER").</summary>
public record AiAppUsageAppResponse(
    string AppCode,
    AiAppUsageTotals Totals,
    IReadOnlyList<AiAppUsageSourceResponse> Sources);

/// <summary>Bir günün uygulama bazında kullanımı (yalnız kullanımı olan uygulamalar). Credits: harcanan AI kredisi.</summary>
public record AiAppUsageDayAppResponse(string AppCode, int RequestCount, long TotalTokens, decimal Credits);

public record AiAppUsageDayResponse(DateOnly Date, IReadOnlyList<AiAppUsageDayAppResponse> Apps);

/// <summary>Bir şirketin dönemdeki kullanımı ve uygulamalara dağılımı (yalnız Sistem Yöneticisi).</summary>
public record AiAppUsageCompanyResponse(
    Guid CompanyId,
    string CompanyName,
    AiAppUsageTotals Totals,
    DateOnly LastUsageDate,
    IReadOnlyList<AiAppUsageDayAppResponse> Apps);

/// <summary>
/// Uygulama bazında AI kullanımı. CanViewAllCompanies: istek yapan Sistem Yöneticisi (maliyet ve şirket dökümü dolu).
/// Companies her zaman dönemdeki bütün şirketlerdir (istekte şirket seçilse de; tablo aynı zamanda seçim listesidir).
/// Days'te kullanımı olmayan gün yer almaz.
/// </summary>
public record AiAppUsageReportResponse(
    DateOnly StartDate,
    DateOnly EndDate,
    bool CanViewAllCompanies,
    Guid? CompanyId,
    string LocalCurrencyCode,
    AiAppUsageTotals Totals,
    IReadOnlyList<AiAppUsageAppResponse> Apps,
    IReadOnlyList<AiAppUsageDayResponse> Days,
    IReadOnlyList<AiAppUsageCompanyResponse> Companies);

// ══════════════════════════════════════════════════════════════
// Tek kaydın (sohbet / soru) maliyeti
// ══════════════════════════════════════════════════════════════

/// <summary>
/// AppCode: kaydın uygulaması (KnowledgeBaseApps). RecordId: AI Sohbet'te konuşma, Soru &amp; Cevap Merkezi'nde soru,
/// Web Sitesi AI Asistanı'nda sohbet oturumu.
/// </summary>
public record AiRecordUsageRequest(string AppCode, Guid RecordId);

/// <summary>
/// Kaydın bir AI isteği. CreatedDate saat dilimiyle döner. CostUsd null: modelin fiyatı tanımlı değil ya da istek
/// başarısız; LocalCost null: ayrıca kur henüz işlenmemiş olabilir. Credits: şirketin AI kredisinden düşen miktar (maliyetin
/// Kredi Ayarları'ndaki oranla karşılığı); CostUsd null ise null.
/// </summary>
public record AiRecordUsageItemResponse(
    DateTime CreatedDate,
    string? Source,
    string? Model,
    bool IsSuccess,
    long? DurationMs,
    int? TotalTokens,
    decimal? CostUsd,
    decimal? LocalCost,
    decimal? Credits = null);

/// <summary>
/// Bir sohbetin / sorunun AI maliyeti (yalnız Sistem Yöneticisi). CostUsd hiçbir isteğin maliyeti bilinmiyorsa null;
/// LocalCost, maliyeti bilinen isteklerden birinin kuru bile işlenmemişse null (eksik toplam gösterilmez).
/// UnpricedCount: başarılı olup modelinin fiyatı tanımlı olmayan, toplama girmeyen istekler. Requests en yeniden eskiye
/// son istekler; toplamlar bütün istekleri kapsar. Credits: kaydın şirketin AI kredisinden düşen toplamı; CostUsd null ise null.
/// </summary>
public record AiRecordUsageResponse(
    string LocalCurrencyCode,
    int RequestCount,
    int UnpricedCount,
    long TotalTokens,
    decimal? CostUsd,
    decimal? LocalCost,
    IReadOnlyList<AiRecordUsageItemResponse> Requests,
    decimal? Credits = null);
