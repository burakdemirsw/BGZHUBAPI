using System;
using System.Collections.Generic;
using System.Linq;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>
/// İki özel sorgu aynı bilgileri mi gösteriyor. Sorgu metni ve adı her yazılışta değişir; dönen kolonlar değişmez, bu yüzden
/// karşılaştırma kolon adlarıyla yapılır.
/// </summary>
internal static class NebimCustomQuerySimilarity
{
    // Yarısı ortak olan sorgular (ürün kodu + ad + stok ile ürün kodu + ad + satış) aynı sorgu sayılmaz.
    private const double SameContentRatio = 0.5;

    /// <param name="columns">Virgülle ayrılmış kolon adları.</param>
    internal static bool IsSimilar(string? columns, string? otherColumns)
    {
        var names = ToSet(columns);
        var otherNames = ToSet(otherColumns);
        if (names.Count == 0 || otherNames.Count == 0)
            return false;

        var commonCount = names.Count(otherNames.Contains);
        return commonCount > SameContentRatio * (names.Count + otherNames.Count - commonCount);
    }

    private static HashSet<string> ToSet(string? columns)
        => (columns ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
