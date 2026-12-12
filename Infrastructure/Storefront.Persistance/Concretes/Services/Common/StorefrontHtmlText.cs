using System.Net;
using System.Text.RegularExpressions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Sitedeki HTML metni (ürün açıklaması) AI'a verilecek düz metne çevirir: stil / script atılır, satırlar ve beden
/// tablosunun hücreleri ("S | M | L") ayrı kalır.
/// </summary>
internal static partial class StorefrontHtmlText
{
    /// <summary>Düz metin; <paramref name="maxLength"/> aşılırsa kelime sınırında kesilip "…" eklenir. Metin yoksa null.</summary>
    public static string? ToPlainText(string? html, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(html))
            return null;

        var text = HiddenContentRegex().Replace(html, " ");
        text = CellBreakRegex().Replace(text, " | ");
        text = BlockEndRegex().Replace(text, "\n");
        text = TagRegex().Replace(text, " ");
        text = WebUtility.HtmlDecode(text);
        text = SpaceRegex().Replace(text, " ");
        text = LineBreakRegex().Replace(text, "\n").Trim();

        if (text.Length == 0)
            return null;
        if (text.Length <= maxLength)
            return text;

        var cut = text.LastIndexOfAny([' ', '\n'], maxLength);
        return text[..(cut > 0 ? cut : maxLength)].TrimEnd() + "…";
    }

    [GeneratedRegex(@"<!--.*?-->|<style\b.*?</style\s*>|<script\b.*?</script\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HiddenContentRegex();

    /// <summary>Aynı satırdaki iki tablo hücresinin arası.</summary>
    [GeneratedRegex(@"</t[dh]\s*>\s*(?=<t[dh]\b)", RegexOptions.IgnoreCase)]
    private static partial Regex CellBreakRegex();

    [GeneratedRegex(@"<\s*(br|/p|/li|/div|/h\d|/tr)\s*/?\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEndRegex();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"[^\S\n]+")]
    private static partial Regex SpaceRegex();

    [GeneratedRegex(@"\s*\n\s*")]
    private static partial Regex LineBreakRegex();
}
