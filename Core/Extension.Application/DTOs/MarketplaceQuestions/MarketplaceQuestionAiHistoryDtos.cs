using System;
using System.Collections.Generic;
using System.Linq;

namespace Extension.Application.DTOs.MarketplaceQuestions;

// ══════════════════════════════════════════════════════════════
// Soru & Cevap: cevap kaynağı ve AI Geçmişi
// ══════════════════════════════════════════════════════════════

/// <summary>dbo.MarketplaceQuestionAnswers.Source değerleri: cevabın nereden verildiği.</summary>
public static class MarketplaceQuestionAnswerSources
{
    /// <summary>Uygulamadan, AI taslağı olmadan yazıldı.</summary>
    public const string Manual = "manual";

    /// <summary>Uygulamadan, AI taslağı üretildikten sonra gönderildi.</summary>
    public const string AiAssisted = "ai_assisted";

    /// <summary>Otomatik cevaplama işi kullanıcı onayı olmadan gönderdi.</summary>
    public const string AiAuto = "ai_auto";

    /// <summary>Pazaryerinin kendi panelinden verildi (senkronla geldi).</summary>
    public const string Marketplace = "marketplace";

    /// <summary>Liste filtresindeki grup: uygulamadan kullanıcı eliyle gönderilen (manual + ai_assisted).</summary>
    public const string AppGroup = "app";

    public static readonly IReadOnlyList<string> All = [Manual, AiAssisted, AiAuto, Marketplace];

    /// <summary>Filtre değerini kaynak kodlarına çevirir; tanınmayan değer null (filtre uygulanmaz).</summary>
    public static IReadOnlyList<string>? ResolveFilter(string? value)
    {
        var code = value?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(code))
            return null;
        if (code == AppGroup)
            return [Manual, AiAssisted];
        return All.Contains(code) ? [code] : null;
    }

    /// <summary>Karşılaştırma için boşlukları tek boşluğa indirir (pazaryeri satır sonu / boşluk ekleyebilir).</summary>
    public static string NormalizeText(string? text) =>
        string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>dbo.MarketplaceQuestionAiAttempts.Outcome değerleri.</summary>
public static class MarketplaceQuestionAiAttemptOutcomes
{
    /// <summary>AI ile Cevapla: taslak kullanıcıya gösterildi, henüz gönderilmedi.</summary>
    public const string Draft = "draft";

    /// <summary>Kullanıcı taslaktan sonra cevabı gönderdi.</summary>
    public const string Sent = "sent";

    /// <summary>Otomatik cevaplama gönderdi.</summary>
    public const string AutoSent = "auto_sent";

    /// <summary>Otomatik cevaplama göndermedi, kontrol için bekletti.</summary>
    public const string Held = "held";

    /// <summary>Taslak üretilemedi ya da gönderilemedi.</summary>
    public const string Failed = "failed";
}

/// <summary>Otomatik cevaplamanın bekletme / hata nedeni kodları (dbo.MarketplaceQuestionAiAttempts.OutcomeReason).</summary>
public static class MarketplaceQuestionAiHoldReasons
{
    /// <summary>AI ya da kural kontrolü inceleme istedi (bilgi yok, şikâyet, çelişki, kural dışı metin…).</summary>
    public const string NeedsReview = "needs_review";

    /// <summary>Konunun cevapları her zaman onay bekler (ayarda öyle seçili ya da şikâyet, sipariş sorunu, diğer).</summary>
    public const string CategoryNotAllowed = "category_not_allowed";

    /// <summary>Cevap gönderilecekti ama pazaryerinde test modu açık; pazaryerine gönderilmedi.</summary>
    public const string TestMode = "test_mode";

    /// <summary>AI boş cevap döndü.</summary>
    public const string EmptyAnswer = "empty_answer";

    /// <summary>AI çağrısı başarısız.</summary>
    public const string AiFailed = "ai_failed";

    /// <summary>Pazaryeri cevabı kabul etmedi / gönderilemedi.</summary>
    public const string SendFailed = "send_failed";
}

/// <summary>Sorunun AI Geçmişi: denemeler eskiden yeniye.</summary>
/// <param name="CanViewRaw">Kullanıcı ham isteği / cevabı ve maliyeti görebilir mi (yalnız Sistem Yöneticisi).</param>
public sealed record MarketplaceQuestionAiHistoryResponse(
    bool CanViewRaw,
    List<MarketplaceQuestionAiAttemptResponse> Attempts);

/// <summary>Bir AI denemesi: ne gördü, ne cevapladı, ne karar verildi.</summary>
/// <param name="RequestSource">mq-draft (AI ile Cevapla) ya da mq-auto-answer (otomatik cevaplama).</param>
/// <param name="UserName">Denemeyi başlatan kullanıcının adı; otomatik cevaplamada boş.</param>
/// <param name="Reasoning">Modelin kendi yazdığı kısa gerekçe.</param>
/// <param name="Outcome">draft, sent, auto_sent, held, failed (<see cref="MarketplaceQuestionAiAttemptOutcomes"/>).</param>
/// <param name="OutcomeReason">held / failed nedeni kodu (<see cref="MarketplaceQuestionAiHoldReasons"/>).</param>
/// <param name="CostUsd">Yalnız <see cref="MarketplaceQuestionAiHistoryResponse.CanViewRaw"/> ise dolu.</param>
/// <param name="Logs">AI'a giden metin ve ham cevap; yalnız <see cref="MarketplaceQuestionAiHistoryResponse.CanViewRaw"/> ise dolu.</param>
public sealed record MarketplaceQuestionAiAttemptResponse(
    Guid Id,
    DateTime StartedDate,
    DateTime CreatedDate,
    string RequestSource,
    string? UserName,
    string? Model,
    string? Tone,
    string? Length,
    bool HasProductInfo,
    int KnowledgeCount,
    int CustomerHistoryCount,
    int ApprovedAnswerCount,
    string? AnswerText,
    string? Category,
    bool NeedsReview,
    string? ReviewReason,
    string? Reasoning,
    string Outcome,
    string? OutcomeReason,
    string? OutcomeNote,
    DateTime? OutcomeDate,
    bool IsSentUnchanged,
    string? ErrorMessage,
    long? DurationMs,
    int? TotalTokens,
    decimal? CostUsd,
    List<MarketplaceQuestionAiAttemptLog>? Logs);

/// <summary>Denemenin AI isteği logu (AiRequestLogs); yedek modele düşüldüyse birden çok olur.</summary>
public sealed record MarketplaceQuestionAiAttemptLog(
    Guid Id,
    DateTime CreatedDate,
    string? Model,
    bool IsSuccess,
    string? ErrorMessage,
    string? RequestBody,
    string? ResponseBody,
    int? TotalTokens,
    decimal? CostUsd,
    long? DurationMs);
