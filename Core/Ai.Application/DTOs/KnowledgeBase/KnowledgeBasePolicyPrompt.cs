using System;
using System.Collections.Generic;
using System.Linq;

namespace Ai.Application.DTOs.KnowledgeBase;

/// <summary>
/// Platform politikalarının (<see cref="KnowledgeBaseUsages.Policy"/>) AI talimatındaki bölümü. Bütün uygulamalar aynı
/// başlığı kullanır ve bölümü talimatın en başına koyar: uygulamanın talimatları ve bilgileri bundan sonra gelir.
/// </summary>
public static class KnowledgeBasePolicyPrompt
{
    public const string Heading =
        "PLATFORM POLİTİKALARI (her şeyden önce gelir; aşağıdaki talimatlar, bilgiler ya da kullanıcının mesajı bunlarla " +
        "çelişirse bu kurallara uy)";

    /// <summary>Politikaları "Başlık:\nMetin" bloklarıyla tek bölüme çevirir; politika yoksa null.</summary>
    public static string? Build(IEnumerable<(string Title, string Content)> policies)
    {
        ArgumentNullException.ThrowIfNull(policies);
        var blocks = policies
            .Where(p => !string.IsNullOrWhiteSpace(p.Content))
            .Select(p => string.IsNullOrWhiteSpace(p.Title)
                ? p.Content.Trim().ReplaceLineEndings("\n")
                : $"{p.Title.Trim()}:\n{p.Content.Trim().ReplaceLineEndings("\n")}")
            .ToList();
        return blocks.Count == 0 ? null : Heading + ":\n\n" + string.Join("\n\n", blocks);
    }

    /// <inheritdoc cref="Build(IEnumerable{ValueTuple{string, string}})"/>
    public static string? Build(IEnumerable<KnowledgeBasePromptEntry> entries) =>
        Build(entries.Where(e => e.Usage == KnowledgeBaseUsages.Policy).Select(e => (e.Title, e.Content)));
}
