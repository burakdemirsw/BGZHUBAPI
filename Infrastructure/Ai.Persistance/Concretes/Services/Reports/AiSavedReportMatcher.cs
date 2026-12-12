using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Domain.Entities;
using Application.Helpers;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Sohbette söylenen adla kayıtlı raporu eşleştirir; büyük / küçük harf, Türkçe harf ve noktalama farkı önemsizdir.</summary>
internal static class AiSavedReportMatcher
{
    /// <summary>
    /// Adıyla açılabilen raporlar: aynı adı taşıyanlardan kullanıcının kendi raporu, yoksa en son düzenlenen. Diğeri Özel
    /// Raporlar ekranından açılır.
    /// </summary>
    internal static List<AiReport> SelectNamed(IEnumerable<AiReport> reports, Guid userId)
        => [.. reports
            .GroupBy(report => Normalize(report.Name))
            .Select(group => group
                .OrderByDescending(report => report.CreatedUserId == userId)
                .ThenByDescending(report => report.UpdatedDate)
                .First())];

    /// <summary>
    /// <see cref="SelectNamed"/> sonucundan birebir uyan rapor; yoksa adı söylenenin içinde geçen ya da söyleneni içeren
    /// raporlar.
    /// </summary>
    internal static List<AiReport> Find(IReadOnlyList<AiReport> namedReports, string name)
    {
        var searched = Normalize(name);
        if (searched.Length == 0)
            return [];

        var named = namedReports.Select(report => (Name: Normalize(report.Name), Report: report)).ToList();
        var exact = named.Where(item => item.Name == searched).ToList();
        var matches = exact.Count > 0
            ? exact
            : named.Where(item => ContainsWords(item.Name, searched) || ContainsWords(searched, item.Name)).ToList();

        return matches.ConvertAll(item => item.Report);
    }

    private static bool ContainsWords(string text, string words)
        => words.Length > 0 && $" {text} ".Contains($" {words} ", StringComparison.Ordinal);

    private static string Normalize(string text)
    {
        var folded = TurkishTextHelper.Normalize(text);
        return string.Join(' ', string.Concat(folded.Select(character => char.IsLetterOrDigit(character) ? character : ' '))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
