using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Arama metnindeki doğrudan ürün göstergesi: sitedeki ürünün linki ya da ürün numarası ("17719", "ürün no 17719").
/// Link verilmişse <see cref="LinkPath"/> doludur ve <see cref="SearchText"/> linkteki ürün adıdır; ürün bulunamazsa
/// (örn. başka sitenin linki) bu kelimelerle aranır.
/// </summary>
internal sealed partial record StorefrontProductReference(string SearchText, string? LinkPath, string? ProductNumber)
{
    private const int MinBareNumberLength = 3;
    private const int MaxNumberLength = 10;

    /// <summary>Ürün numarasının yanında yazılan, aramaya etkisi olmayan kelimeler (arama metni biçiminde).</summary>
    private static readonly HashSet<string> NumberWords = new(StringComparer.Ordinal)
    {
        "urun", "urunu", "urunun", "no", "nolu", "numara", "numarasi", "numarali", "kod", "kodu", "kodlu", "id", "kart", "karti",
    };

    public bool IsLink => LinkPath is not null;

    public static StorefrontProductReference Parse(string? query)
    {
        var text = query?.Trim() ?? string.Empty;
        return ParseLink(text) ?? new StorefrontProductReference(text, null, ParseNumber(text));
    }

    private static StorefrontProductReference? ParseLink(string text)
    {
        var match = Link().Match(text);
        if (!match.Success)
            return null;

        var value = match.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']', '"', '\'');
        if (!value.Contains("://", StringComparison.Ordinal))
            value = "https://" + value;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return null;

        var path = Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/');
        var slug = path[(path.LastIndexOf('/') + 1)..];
        if (slug.Length == 0)
            return null;

        // Ticimax ürün adresi ürün numarasıyla biter: /gogus-buzgulu-saten-elbise-17719
        var number = TrailingNumber().Match(slug);
        var name = number.Success ? slug[..number.Index] : slug;
        return new StorefrontProductReference(name.Replace('-', ' '), path, number.Success ? number.Groups[1].Value : null);
    }

    private static string? ParseNumber(string text)
    {
        var tokens = StorefrontSearchText.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var rest = tokens.Where(t => !NumberWords.Contains(t)).ToList();
        if (rest.Count != 1 || rest[0].Length > MaxNumberLength || !rest[0].All(char.IsAsciiDigit))
            return null;

        // Yalnız "36" yazan ziyaretçi beden soruyordur; kısa sayı ancak "ürün no 36" gibi yazılırsa ürün numarasıdır.
        return rest[0].Length >= MinBareNumberLength || tokens.Length > 1 ? rest[0] : null;
    }

    [GeneratedRegex(@"(?:https?://|www\.)\S+|\b[\w-]+(?:\.[\w-]+)+/\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Link();

    [GeneratedRegex(@"-(\d{1,10})$")]
    private static partial Regex TrailingNumber();
}
