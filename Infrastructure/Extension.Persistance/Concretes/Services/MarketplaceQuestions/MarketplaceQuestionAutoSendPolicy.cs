using System;
using System.Collections.Generic;
using System.Linq;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Domain.Entities;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Bir pazaryerinde AI cevabının kendiliğinden mi gideceği, onay mı bekleyeceği. Her konunun üç seçeneği vardır:
/// otomatik gönder, AI emin olmasa da (<see cref="MarketplaceQuestionAiChannelSetting.AlwaysSendCategories"/>), AI emin değilse onay bekle
/// (yalnız <see cref="MarketplaceQuestionAiChannelSetting.AutoAnswerCategories"/>), her zaman onay bekle (ikisinde de yok).
/// Sipariş sorunu, şikâyet ve diğer konular seçilemez, her zaman onay bekler. Otomatik cevaplama ile Test Alanı aynı
/// kuralı kullanır.
/// </summary>
internal sealed class MarketplaceQuestionAutoSendPolicy
{
    private readonly HashSet<string> _autoCategories;
    private readonly HashSet<string> _alwaysSendCategories;

    public MarketplaceQuestionAutoSendPolicy(MarketplaceQuestionAiChannelSetting setting)
    {
        _autoCategories = ToSet(setting.AutoAnswerCategories);
        _alwaysSendCategories = ToSet(setting.AlwaysSendCategories);
        _alwaysSendCategories.IntersectWith(_autoCategories);
    }

    /// <summary>Cevabın onay bekleme nedeni (kod ve açıklama); kendiliğinden gönderilecekse null.</summary>
    public (string Reason, string Note)? FindHold(MarketplaceQuestionAiDraftResponse draft)
    {
        if (draft.NeedsReview && !SkipsReview(draft))
            return (MarketplaceQuestionAiHoldReasons.NeedsReview, $"AI emin olmadığı için onay bekliyor: {draft.ReviewReason}");
        if (string.IsNullOrWhiteSpace(draft.AnswerText))
            return (MarketplaceQuestionAiHoldReasons.EmptyAnswer, "AI boş cevap döndü; gönderilmedi.");
        if (!_autoCategories.Contains(draft.Category))
            return (MarketplaceQuestionAiHoldReasons.CategoryNotAllowed, "Bu konudaki cevaplar her zaman onay bekler; gönderilmedi.");
        return null;
    }

    /// <summary>AI kontrol istedi ama konuda "Otomatik gönder" seçili: cevap yine de gönderilir.</summary>
    public bool SkipsReview(MarketplaceQuestionAiDraftResponse draft) =>
        draft.NeedsReview && !draft.IsReviewMandatory && _alwaysSendCategories.Contains(draft.Category);

    private static HashSet<string> ToSet(string? categories) =>
        MarketplaceQuestionAiSettingService.ParseCategories(categories)
            .Intersect(MarketplaceQuestionAiCategories.AutoAnswerable, StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
