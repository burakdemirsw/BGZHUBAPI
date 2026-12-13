using System;
using System.Collections.Generic;
using System.Linq;
using Application.Helpers.SizeAdvice;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Benzer ürün sıralamasının puanı ve varyant adından ("Kırmızı / S") beden / renk eşleştirme.</summary>
internal static class StorefrontSimilarityRules
{
    /// <summary>
    /// Adı birebir aynı olan ürünün puanı. Görsel benzerliğin alt sınırıyla (0,75) aynıdır: aynı renkte, görünüşü benzeyen
    /// ürün yalnız adı benzeyenden önce gelir.
    /// </summary>
    private const double NameWeight = 0.75;

    /// <summary>
    /// Aranan renkteki ürünün ek puanı. Görünüşü ya da adı benzeyenler arasında aranan renk öne geçer; yalnız rengi tutan
    /// ilgisiz ürün (kırmızı eşofman yerine kırmızı plaj takımı) başka renkteki benzerin önüne geçemez.
    /// </summary>
    private const double ColorBonus = 0.5;

    private const int MinWordLength = 2;
    private const int MinPrefixLength = 4;

    public static double Score(double? visualSimilarity, double nameSimilarity, bool matchesColor)
        => (visualSimilarity ?? nameSimilarity * NameWeight) + (matchesColor ? ColorBonus : 0);

    /// <summary>İki ürün adının ortak kelime oranı (0-1). Ek almış kelime de aynı sayılır ("takım" / "takımı").</summary>
    public static double NameSimilarity(string left, string right)
    {
        var (leftWords, rightWords) = (Words(left), Words(right));
        if (leftWords.Count == 0 || rightWords.Count == 0)
            return 0;

        var shared = leftWords.Count(l => rightWords.Any(r => IsSameWord(l, r)));
        return Math.Min(1, 2d * shared / (leftWords.Count + rightWords.Count));
    }

    /// <summary>Metinde (varyant adı ya da dizindeki arama metni) rengin bütün kelimeleri geçiyor mu.</summary>
    public static bool MatchesColor(string text, string color)
    {
        var words = Words(text);
        var colorWords = Words(color);
        return colorWords.Count > 0 && colorWords.All(c => words.Any(w => w.StartsWith(c, StringComparison.Ordinal)));
    }

    /// <summary>Varyant istenen bedende mi. "S/M" iki bedene de uyar; XXL = 2XL, kadın bedeninde S = 36.</summary>
    public static bool HasSize(string variantLabel, string size)
        => LabelParts(variantLabel).Any(part => IsSameSize(part, size) || part.Split('/', '-').Any(side => IsSameSize(side, size)));

    /// <summary>Ürünün tek rengi; varyantları birden çok renkteyse ya da renk yazmıyorsa null.</summary>
    public static string? SingleColor(IEnumerable<string> variantLabels)
    {
        var colors = variantLabels
            .SelectMany(LabelParts)
            .Where(part => !part.Any(char.IsDigit) && SizeScale.Parse(part, isMale: false) is null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(2)
            .ToList();
        return colors.Count == 1 ? colors[0] : null;
    }

    private static string[] LabelParts(string variantLabel)
        => variantLabel.Split(" / ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static bool IsSameSize(string left, string right)
    {
        var text = StorefrontSearchText.Normalize(left);
        if (text.Length > 0 && text == StorefrontSearchText.Normalize(right))
            return true;

        return SizeScale.Parse(left, isMale: false) is { IsOneSize: false } first
            && SizeScale.Parse(right, isMale: false) is { IsOneSize: false } second
            && first.Rank.Equals(second.Rank);
    }

    private static bool IsSameWord(string left, string right)
        => left == right
            || Math.Min(left.Length, right.Length) >= MinPrefixLength
                && (left.StartsWith(right, StringComparison.Ordinal) || right.StartsWith(left, StringComparison.Ordinal));

    private static List<string> Words(string text)
        => StorefrontSearchText.Normalize(text)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= MinWordLength)
            .Distinct()
            .ToList();
}
