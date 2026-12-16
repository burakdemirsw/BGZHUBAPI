using System.Net;
using System.Text.RegularExpressions;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions.Adapters;

/// <summary>Pazaryerinin HTML ürün açıklamasını AI'a verilecek düz metne çevirir (ürün bilgisi okuyucuları ortak kullanır).</summary>
internal static partial class MarketplaceProductText
{
    /// <summary>Satır sonlarını korur, etiketleri ve fazla boşlukları atar; uzun metin <paramref name="maxLength"/>'te kesilir.</summary>
    public static string ToPlainText(string? html, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        var text = BlockTagRegex().Replace(html, "\n");
        text = TagRegex().Replace(text, " ");
        text = WebUtility.HtmlDecode(text);
        text = SpaceRegex().Replace(text, " ");
        text = NewLineRegex().Replace(text, "\n").Trim();

        return text.Length <= maxLength ? text : text[..maxLength] + "…";
    }

    [GeneratedRegex(@"<\s*(br|/p|/li|/div|/h\d|/tr)\s*/?\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockTagRegex();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"[ \t\r\f\v]+")]
    private static partial Regex SpaceRegex();

    [GeneratedRegex(@"\s*\n\s*")]
    private static partial Regex NewLineRegex();
}
