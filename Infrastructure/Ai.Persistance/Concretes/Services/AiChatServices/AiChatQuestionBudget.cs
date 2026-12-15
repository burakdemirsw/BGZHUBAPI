#nullable enable

using Ai.Application.DTOs.AiAppAnswer;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Bir sorunun bütçesi: seçilen düşünme düzeyine göre araç turu, token, tutar ve internette arama sınırları. Sınır dolunca
/// soru yarıda kalmaz; model araçları kapatılarak eldeki sonuçlarla cevap yazar.
/// </summary>
/// <param name="webSearch">Bu soruda internette arama sınırları; boşsa aranmaz.</param>
/// <param name="maxTokensPerQuestion">En düşük düzeyin token sınırı (MaxTokensPerQuestion); 0 ise sınır yoktur.</param>
internal sealed class AiChatQuestionBudget(AiAnswerRules rules, AiWebSearchLimits? webSearch, int maxTokensPerQuestion)
{
    private const string AnswerNowNote =
        "Bu soru için araç kullanımı sınırına ulaşıldı. Yeni araç çağırma; şu ana kadarki sonuçlarla cevap ver. Sonuçlar soruyu tam cevaplamıyorsa neyin eksik kaldığını açıkça söyle.";

    private const string WebSearchClosedNote =
        "Bu soru için internette arama hakkı doldu; yeni arama yapma ve sayfa açma. Gerekirse firma araçlarını kullan, sonra eldeki sonuçlarla cevap ver.";

    private readonly long _maxTokens = (long)maxTokensPerQuestion * rules.Effort.TokenBudgetFactor;
    private long _usedTokens;
    private decimal _costUsd;

    public int Rounds { get; private set; }
    public int WebSearchCount { get; private set; }
    public bool IsRoundLimitReached => Rounds >= rules.Effort.MaxToolRounds;

    /// <summary>Model bu soruda internetten bir şey okudu.</summary>
    public bool HasReadWeb { get; private set; }

    /// <param name="isToolUseClosed">Model araç çağırmadan son cevabını yazar.</param>
    /// <remarks>Arama sınırları soru boyunca aynı gider: araç listesi değişirse Claude önceki yanıtlarını reddeder.</remarks>
    public AiCallOptions ToCallOptions(bool isToolUseClosed = false)
        => new(webSearch, isToolUseClosed, rules.ModelEffort, rules.Effort.TimeoutSeconds, rules.Effort.IsDeepResearch);

    public void Record(OpenAiCallResult result)
    {
        _usedTokens += result.TotalTokens ?? (result.InputTokens ?? 0) + (result.OutputTokens ?? 0);
        _costUsd += result.CostUsd ?? 0;
        WebSearchCount += result.WebSearchCount;
        HasReadWeb |= result.HasWebContent;
    }

    /// <summary>Araç turu bitti; modele sıradaki istekte verilecek not ve isteğin son olup olmadığı.</summary>
    public AiChatBudgetStep CompleteRound()
    {
        Rounds++;
        var isWebSearchUsedUp = webSearch is not null && WebSearchCount >= webSearch.MaxSearches;
        var isLast = IsRoundLimitReached
            || (_maxTokens > 0 && _usedTokens >= _maxTokens)
            || (rules.MaxCostUsd is { } maxCostUsd && _costUsd >= maxCostUsd)
            // Uyarıya rağmen aramayı sürdürüyor
            || (isWebSearchUsedUp && WebSearchCount > webSearch!.MaxSearches);

        return new AiChatBudgetStep(isLast, isLast ? AnswerNowNote : isWebSearchUsedUp ? WebSearchClosedNote : null);
    }
}

/// <param name="IsLast">Sıradaki istekte araçlar kapatılır, gelen cevap son cevaptır.</param>
/// <param name="Note">Son araç sonucunun içine yazılacak not; yoksa null.</param>
internal sealed record AiChatBudgetStep(bool IsLast, string? Note);
