using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Domain.Entities;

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
            .GroupBy(report => AiReportText.NormalizeWords(report.Name))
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
        var searched = AiReportText.NormalizeWords(name);
        if (searched.Length == 0)
            return [];

        var named = namedReports.Select(report => (Name: AiReportText.NormalizeWords(report.Name), Report: report)).ToList();
        var exact = named.Where(item => item.Name == searched).ToList();
        var matches = exact.Count > 0
            ? exact
            : named.Where(item => AiReportText.ContainsWords(item.Name, searched) || AiReportText.ContainsWords(searched, item.Name)).ToList();

        return matches.ConvertAll(item => item.Report);
    }
}
