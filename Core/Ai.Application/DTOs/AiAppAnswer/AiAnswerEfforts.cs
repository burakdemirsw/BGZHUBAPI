#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace Ai.Application.DTOs.AiAppAnswer;

/// <summary>
/// Kullanıcının soru sorarken seçtiği düşünme düzeyi: modelin ne kadar düşüneceğini, internette ne kadar araştıracağını ve
/// soruya ne kadar bütçe ayrılacağını birlikte belirler.
/// </summary>
/// <param name="Code">Sağlayıcıların düşünme seviyesi (reasoning effort) ile aynı kod.</param>
/// <param name="LimitPercent">Ayardaki arama ve sayfa sınırının bu düzeyde kullanılabilen yüzdesi.</param>
/// <param name="TokenBudgetFactor">Soru başına token sınırının (MaxTokensPerQuestion) katı.</param>
/// <param name="MaxToolRounds">Bir soruda en fazla araç turu.</param>
/// <param name="TimeoutSeconds">Modele giden tek istek en az bu kadar beklenir; düşünme uzadıkça cevap geç gelir.</param>
/// <param name="IsDeepResearch">Model soruyu parçalara bölüp çok kaynaktan araştırır ve rapor yazar.</param>
public sealed record AiAnswerEffort(
    string Code,
    int LimitPercent,
    int TokenBudgetFactor,
    int MaxToolRounds,
    int TimeoutSeconds,
    bool IsDeepResearch);

public static class AiAnswerEfforts
{
    /// <summary>Düşükten yükseğe.</summary>
    public static readonly IReadOnlyList<AiAnswerEffort> All =
    [
        new("low", LimitPercent: 10, TokenBudgetFactor: 1, MaxToolRounds: 20, TimeoutSeconds: 60, IsDeepResearch: false),
        new("medium", LimitPercent: 25, TokenBudgetFactor: 1, MaxToolRounds: 20, TimeoutSeconds: 60, IsDeepResearch: false),
        new("high", LimitPercent: 50, TokenBudgetFactor: 2, MaxToolRounds: 30, TimeoutSeconds: 180, IsDeepResearch: false),
        new("xhigh", LimitPercent: 75, TokenBudgetFactor: 4, MaxToolRounds: 40, TimeoutSeconds: 480, IsDeepResearch: true),
        new("max", LimitPercent: 100, TokenBudgetFactor: 6, MaxToolRounds: 60, TimeoutSeconds: 600, IsDeepResearch: true)
    ];

    /// <summary>
    /// Düşünme kapalıyken seçilebilecek en yüksek düzey: derin araştırma düşünmeden yapılmaz, bazı Claude modelleri (Haiku 5.5,
    /// Sonnet 5.5) daha yükseğini düşünmesiz kabul etmez.
    /// </summary>
    public const string MaxWithoutThinking = "high";

    private const string FallbackCode = "medium";

    public static AiAnswerEffort? Find(string? code)
        => All.FirstOrDefault(effort => string.Equals(effort.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>İlk tanınan kodun düzeyi; hiçbiri tanınmazsa orta. İzin verilen en yüksek düzeyi geçmez.</summary>
    /// <param name="maxCode">İzin verilen en yüksek düzey; boşsa sınır yoktur.</param>
    public static AiAnswerEffort Resolve(string? maxCode, params string?[] codes)
    {
        var effort = codes.Select(Find).FirstOrDefault(item => item is not null) ?? Find(FallbackCode)!;
        return Find(maxCode) is { } max && max.LimitPercent < effort.LimitPercent ? max : effort;
    }

    /// <summary>İki üst sınırdan düşük olanın kodu; boş sınır "sınır yok" demektir.</summary>
    public static string? LowerOf(string? maxCode, string? otherMaxCode)
    {
        var max = Find(maxCode);
        var other = Find(otherMaxCode);
        if (max is null || other is null)
            return (max ?? other)?.Code;
        return (max.LimitPercent <= other.LimitPercent ? max : other).Code;
    }
}
