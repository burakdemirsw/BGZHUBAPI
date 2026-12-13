using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Arama metnindeki doğrudan ürün göstergesi: sitedeki ürünün linki ya da ürün numarası ("17719", "ürün no 17719",
/// "#17719 var mı").
/// Link verilmişse <see cref="LinkPath"/> doludur ve <see cref="SearchText"/> linkteki ürün adıdır; ürün bulunamazsa
/// (örn. başka sitenin linki) bu kelimelerle aranır.
/// </summary>
internal sealed partial record StorefrontProductReference(string SearchText, string? LinkPath, string? ProductNumber)
{
    private const int MinBareNumberLength = 3;
    private const int MaxNumberLength = 10;
    /// <summary>Dizindeki ürün adresinin en fazla uzunluğu; daha uzun yol ürün sayfası olamaz.</summary>
    private const int MaxPagePathLength = 500;

    public const string HomePath = "/";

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

    /// <summary>
    /// Tarayıcıdaki sayfa yolunu dizindeki ürün adresinin biçimine çevirir: "/saten-elbise-17719". Sorgu, çapa ve sondaki "/"
    /// atılır; ana sayfa <see cref="HomePath"/>, geçersiz değer null döner.
    /// </summary>
    public static string? ParsePagePath(string? pagePath)
    {
        var text = pagePath?.Trim() ?? string.Empty;
        if (!text.StartsWith('/'))
            return null;

        var path = HomePath + Uri.UnescapeDataString(text.Split('?', '#')[0]).Trim('/');
        return path.Length <= MaxPagePathLength ? path : null;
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
        // Numara olduğu açıkça yazılmışsa cümlenin geri kalanına bakılmaz ("#17719 var mı", "17719 nolu ürünün bedenleri").
        var normalized = StorefrontSearchText.Normalize(text);
        var marked = HashNumber().Match(text) is { Success: true } hash ? hash : NamedNumber().Match(normalized);
        if (marked.Success)
            return marked.Groups["number"].Value;

        var tokens = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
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

    [GeneratedRegex(@"(?<![\w#])#\s?(?<number>[0-9]{1,10})(?!\w)")]
    private static partial Regex HashNumber();

    /// <summary>Arama biçimindeki metinde "urun no 17719" ya da "17719 nolu urun" (sipariş numarası karışmasın diye "urun" aranır).</summary>
    [GeneratedRegex(@"\burun(?:u|un|unun)? (?:no|nolu|numara|numarasi|numarali|kodu?|kodlu|id) (?<number>[0-9]{1,10})\b|\b(?<number>[0-9]{1,10}) (?:nolu|no lu|numarali|kodlu) urun")]
    private static partial Regex NamedNumber();
}
