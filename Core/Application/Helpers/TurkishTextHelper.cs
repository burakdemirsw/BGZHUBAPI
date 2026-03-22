using System;
using System.Collections.Generic;
using System.Text;

namespace Application.Helpers;

/// <summary>
/// Türkçe metin normalizasyonu ve fuzzy matching.
/// Yazım hatalarını, karakter varyasyonlarını ve tekrarlanan harfleri tolere eder.
/// </summary>
public static class TurkishTextHelper
{
    private static readonly Dictionary<char, char> TurkishCharMap = new()
    {
        ['ç'] = 'c', ['Ç'] = 'c',
        ['ğ'] = 'g', ['Ğ'] = 'g',
        ['ı'] = 'i', ['I'] = 'i',
        ['İ'] = 'i',
        ['ö'] = 'o', ['Ö'] = 'o',
        ['ş'] = 's', ['Ş'] = 's',
        ['ü'] = 'u', ['Ü'] = 'u'
    };

    /// <summary>
    /// Türkçe karakterleri ASCII'ye çevirir, küçük harfe dönüştürür, tekrar harfleri siler.
    /// "İsstanbul" → "istanbul", "Çankırı" → "cankiri", "ıstnbl" → "istnbl"
    /// </summary>
    public static string Normalize(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var sb = new StringBuilder(input.Length);

        foreach (var ch in input.Trim())
        {
            var lower = char.ToLowerInvariant(ch);
            var mapped = TurkishCharMap.TryGetValue(ch, out var replacement) ? replacement : lower;

            if (sb.Length > 0 && sb[sb.Length - 1] == mapped && char.IsLetter(mapped))
                continue;

            sb.Append(mapped);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Levenshtein (edit) mesafesi. Bellek: O(n).
    /// </summary>
    public static int LevenshteinDistance(string source, string target)
    {
        if (string.IsNullOrEmpty(source)) return target?.Length ?? 0;
        if (string.IsNullOrEmpty(target)) return source.Length;

        var sLen = source.Length;
        var tLen = target.Length;

        var prev = new int[tLen + 1];
        var curr = new int[tLen + 1];

        for (var j = 0; j <= tLen; j++) prev[j] = j;

        for (var i = 1; i <= sLen; i++)
        {
            curr[0] = i;
            for (var j = 1; j <= tLen; j++)
            {
                var cost = source[i - 1] == target[j - 1] ? 0 : 1;
                curr[j] = Math.Min(
                    Math.Min(curr[j - 1] + 1, prev[j] + 1),
                    prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }

        return prev[tLen];
    }

    /// <summary>
    /// Aday listesinden en iyi eşleşmeyi bulur.
    /// Sıra: 1) Exact → 2) Contains → 3) Levenshtein
    /// </summary>
    public static T? FindBestMatch<T>(
        string input,
        IReadOnlyList<(T Item, string Name)> candidates,
        int maxDistance = 3) where T : class
    {
        var normalized = Normalize(input);
        if (string.IsNullOrEmpty(normalized))
            return null;

        T? bestItem = null;
        var bestDistance = int.MaxValue;

        foreach (var (item, name) in candidates)
        {
            var normalizedName = Normalize(name);

            if (normalizedName == normalized)
                return item;

            if (bestDistance > 1 &&
                (normalizedName.Contains(normalized) || normalized.Contains(normalizedName)))
            {
                bestItem = item;
                bestDistance = 1;
                continue;
            }

            var distance = LevenshteinDistance(normalized, normalizedName);
            var threshold = Math.Min(maxDistance, Math.Max(1, normalizedName.Length / 3));

            if (distance < bestDistance && distance <= threshold)
            {
                bestItem = item;
                bestDistance = distance;
            }
        }

        return bestItem;
    }
}
