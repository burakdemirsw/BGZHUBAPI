using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.MarketplaceQuestions;

// ══════════════════════════════════════════════════════════════
// Soru & Cevap raporu (şirket token'daki kullanıcıdan; başka şirketi yalnız Sistem Yöneticisi açar)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// Rapor isteği: soru tarihi aralığı (boşsa son 30 gün, en fazla 366 gün) ve isteğe bağlı pazaryeri.
/// </summary>
/// <param name="CompanyId">Boşsa kullanıcının şirketi; başka şirketi yalnız Sistem Yöneticisi isteyebilir.</param>
public sealed record MarketplaceQuestionReportRequest(
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? ProviderCode = null,
    Guid? CompanyId = null);

/// <summary>Aralıktaki soruların cevaplanma performansı, cevap kaynakları, konular, günlük seyir ve en çok soru alan ürünler.</summary>
/// <param name="AnsweredCount">Reddedilmemiş en az bir cevabı olan soru.</param>
/// <param name="ExpiredCount">Cevaplanmadan süresi dolan soru (durum CLOSED).</param>
/// <param name="UrgentCount">Aralıktaki sorulardan şu an acil olanlar (<see cref="MarketplaceQuestionUrgency"/>).</param>
/// <param name="AverageResponseMinutes">Soru ile ilk (reddedilmemiş) cevap arasındaki ortalama süre; cevaplanan soru yoksa null.</param>
/// <param name="AnsweredWithin24HoursCount">İlk cevabı 24 saat içinde verilen soru.</param>
/// <param name="RejectedAnswerCount">Pazaryerinin reddettiği cevap sayısı.</param>
/// <param name="UncategorizedCount">AI taslağı olmadığı için konusu bilinmeyen soru.</param>
/// <param name="SourceTimes">Cevap kaynağına göre ilk cevap süresi.</param>
/// <param name="Users">Uygulamadan cevap veren kullanıcılar (en çok cevap verenden).</param>
/// <param name="AutoHoldReasons">Otomatik cevaplamanın göndermediği denemelerin nedenleri (<see cref="MarketplaceQuestionAiHoldReasons"/>).</param>
public sealed record MarketplaceQuestionReportResponse(
    DateTime StartDate,
    DateTime EndDate,
    int TotalCount,
    int AnsweredCount,
    int OpenCount,
    int ExpiredCount,
    int UrgentCount,
    double? AverageResponseMinutes,
    double? MedianResponseMinutes,
    int AnsweredWithin24HoursCount,
    int RejectedAnswerCount,
    MarketplaceQuestionReportAnswerSources AnswerSources,
    List<MarketplaceQuestionReportPlatform> Platforms,
    List<MarketplaceQuestionReportCategory> Categories,
    int UncategorizedCount,
    List<MarketplaceQuestionReportDay> Days,
    List<MarketplaceQuestionReportProduct> Products,
    List<MarketplaceQuestionReportRejectReason> RejectReasons,
    List<MarketplaceQuestionReportSourceTime> SourceTimes,
    List<MarketplaceQuestionReportUser> Users,
    List<MarketplaceQuestionReportHoldReason> AutoHoldReasons);

/// <summary>Cevaplanan soruların cevabı nereden verildi (sorunun ilk reddedilmemiş cevabının kaynağı).</summary>
/// <param name="AutoCount">AI otomatik cevaplama işi, kullanıcı onayı olmadan gönderdi.</param>
/// <param name="AiAssistedCount">Panelden, AI taslağı üretildikten sonra gönderildi.</param>
/// <param name="AiUnchangedCount">AiAssistedCount içinde taslağı değiştirilmeden gönderilenler (AI'ın isabeti).</param>
/// <param name="ManualCount">Panelden, AI taslağı olmadan yazıldı.</param>
/// <param name="MarketplaceCount">Pazaryerinin kendi panelinden cevaplandı.</param>
public sealed record MarketplaceQuestionReportAnswerSources(
    int AutoCount,
    int AiAssistedCount,
    int AiUnchangedCount,
    int ManualCount,
    int MarketplaceCount);

public sealed record MarketplaceQuestionReportPlatform(
    string ProviderCode,
    string ProviderName,
    string? ProviderPhotoUrl,
    int TotalCount,
    int AnsweredCount,
    int OpenCount,
    double? AverageResponseMinutes,
    int AppCount = 0,
    int AutoCount = 0,
    int MarketplaceCount = 0);

/// <param name="Category">AI taslağının konusu (size_recommendation, shipping ...).</param>
/// <param name="AiAssistedCount">Bu konuda AI taslağıyla uygulamadan gönderilen cevap.</param>
/// <param name="EditedCount">AiAssistedCount içinde taslağı değiştirilerek gönderilen.</param>
public sealed record MarketplaceQuestionReportCategory(string Category, int Count, int AiAssistedCount = 0, int EditedCount = 0);

/// <param name="Date">Gün (Türkiye saatiyle, saat kısmı 00:00).</param>
/// <param name="QuestionCount">O gün sorulan soru.</param>
/// <param name="AnsweredCount">O gün sorulup cevaplanan soru.</param>
/// <param name="AppCount">AnsweredCount içinde uygulamadan (elle + AI destekli) cevaplanan.</param>
/// <param name="AutoCount">AnsweredCount içinde otomatik cevaplanan.</param>
/// <param name="MarketplaceCount">AnsweredCount içinde pazaryeri panelinden cevaplanan.</param>
public sealed record MarketplaceQuestionReportDay(
    DateTime Date, int QuestionCount, int AnsweredCount, int AppCount = 0, int AutoCount = 0, int MarketplaceCount = 0);

/// <summary>En çok soru alan ürün (pazaryeri + ürün kodu).</summary>
/// <param name="TopCategory">Ürünün sorularında en sık AI konusu; taslak yoksa null.</param>
public sealed record MarketplaceQuestionReportProduct(
    string ProviderCode,
    string ProviderName,
    string ProductCode,
    string? ProductName,
    string? ImageUrl,
    string? ProductUrl,
    int QuestionCount,
    int OpenCount,
    DateTime LastQuestionDate,
    string? TopCategory);

public sealed record MarketplaceQuestionReportRejectReason(string Reason, int Count);

/// <param name="Source">Cevap kaynağı (<see cref="MarketplaceQuestionAnswerSources"/>).</param>
/// <param name="Count">Bu kaynaktan cevaplanan soru.</param>
public sealed record MarketplaceQuestionReportSourceTime(string Source, int Count, double? AverageMinutes, double? MedianMinutes);

/// <summary>Uygulamadan cevap veren kullanıcı.</summary>
/// <param name="AnswerCount">Kullanıcının cevapladığı soru (ilk reddedilmemiş cevabı onun).</param>
/// <param name="AiAssistedCount">AnswerCount içinde AI taslağıyla gönderilen.</param>
/// <param name="AiUnchangedCount">AiAssistedCount içinde taslağı değiştirmeden gönderilen.</param>
/// <param name="RejectedCount">Kullanıcının pazaryerinde reddedilen cevabı.</param>
/// <param name="MedianResponseMinutes">Soru ile kullanıcının cevabı arasındaki ortanca süre.</param>
public sealed record MarketplaceQuestionReportUser(
    string UserName,
    int AnswerCount,
    int AiAssistedCount,
    int AiUnchangedCount,
    int RejectedCount,
    double? MedianResponseMinutes);

/// <param name="Reason">Bekletme / hata nedeni kodu (<see cref="MarketplaceQuestionAiHoldReasons"/>).</param>
public sealed record MarketplaceQuestionReportHoldReason(string Reason, int Count);
