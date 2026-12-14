using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SiteKnowledge;

/// <summary>Sayfadaki bağlantı ve üzerindeki yazı.</summary>
internal sealed record StorefrontSiteLink(Uri Url, string Text);

/// <summary>Çözülen sayfa. Lines: görünen metnin satırları; yalnız bağlantıdan oluşan satırlar (menüler) alınmaz.</summary>
internal sealed record StorefrontParsedPage(Uri Url, string Title, IReadOnlyList<string> Lines, IReadOnlyList<StorefrontSiteLink> Links);

/// <summary>
/// Sitenin HTML sayfasından başlığı, metni ve bağlantıları çıkarır. Düzenli ifadelerin süre sınırı vardır
/// (RegexMatchTimeoutException): sayfa yabancı sitenindir, bozuk HTML sunucuyu meşgul etmesin.
/// </summary>
internal static partial class StorefrontSitePageParser
{
    private const int RegexTimeout = 3000;
    private const int MaxTitleLength = 120;
    private const int MinPhoneDigits = 7;
    /// <summary>Bağlantının metindeki yerini işaretler; menü satırları bununla ayıklanır.</summary>
    private const char LinkStart = '\u0001';
    private const char LinkEnd = '\u0002';

    public static StorefrontParsedPage Parse(Uri url, string html)
    {
        var body = ProtectedEmailRegex().Replace(HiddenContentRegex().Replace(html, " "), match => $" {DecodeEmail(match.Groups["code"].Value)} ");
        var links = new List<StorefrontSiteLink>();
        var marked = AnchorRegex().Replace(body, match => MarkAnchor(url, match, links));
        var text = StorefrontHtmlText.ToPlainText(BlockRegex().Replace(marked, "</div>"), int.MaxValue) ?? string.Empty;

        return new StorefrontParsedPage(url, ReadTitle(html) ?? url.Host, VisibleLines(text), links);
    }

    /// <summary>
    /// Telefon ve e-posta bağlantısı bilgidir, menü satırı sayılmaz. Üzerinde numara yazmıyorsa ("Bizi arayın") numara
    /// adresinden alınır.
    /// </summary>
    private static string MarkAnchor(Uri page, Match match, List<StorefrontSiteLink> links)
    {
        var href = WebUtility.HtmlDecode(match.Groups["href"].Value.Trim('"', '\'', ' '));
        var inner = match.Groups["text"].Value;

        if (ContactRegex().Match(href) is { Success: true } contact)
        {
            var text = TagRegex().Replace(inner, string.Empty);
            var hasContact = text.Contains('@') || text.Count(char.IsAsciiDigit) >= MinPhoneDigits;
            return hasContact ? inner : $"{inner} {WebUtility.HtmlEncode(Uri.UnescapeDataString(contact.Groups["value"].Value))} ";
        }

        if (Uri.TryCreate(page, href, out var target) && target.Scheme is "http" or "https")
            links.Add(new StorefrontSiteLink(target, StorefrontHtmlText.ToPlainText(inner, MaxTitleLength) ?? string.Empty));
        return $"{LinkStart}{inner}{LinkEnd}";
    }

    private static List<string> VisibleLines(string text)
    {
        var lines = new List<string>();
        var isInLink = false;
        foreach (var line in text.Split('\n'))
        {
            var hasOwnText = false;
            foreach (var ch in line)
            {
                if (ch is LinkStart or LinkEnd)
                    isInLink = ch == LinkStart;
                else if (!isInLink && char.IsLetterOrDigit(ch))
                    hasOwnText = true;
            }

            if (hasOwnText)
                lines.Add(line.Replace(LinkStart.ToString(), string.Empty).Replace(LinkEnd.ToString(), string.Empty).Trim());
        }
        return lines;
    }

    /// <summary>Cloudflare'in gizlediği e-posta: ilk bayt anahtardır, kalanı onunla XOR'lanmıştır.</summary>
    private static string DecodeEmail(string code)
    {
        if (code.Length < 4 || code.Length % 2 != 0)
            return string.Empty;
        var bytes = Convert.FromHexString(code);
        return WebUtility.HtmlEncode(Encoding.UTF8.GetString(bytes.Skip(1).Select(b => (byte)(b ^ bytes[0])).ToArray()));
    }

    private static string? ReadTitle(string html)
        => StorefrontHtmlText.ToPlainText(TitleRegex().Match(html).Groups[1].Value, MaxTitleLength)?.Replace('\n', ' ');

    [GeneratedRegex(@"<!--.*?-->|<(head|script|style|noscript|svg|template|select|iframe)\b.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline, RegexTimeout)]
    private static partial Regex HiddenContentRegex();

    [GeneratedRegex(@"<a\s[^>]*?\bhref\s*=\s*(?<href>""[^""]*""|'[^']*'|[^\s>]+)[^>]*>(?<text>.*?)</a\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline, RegexTimeout)]
    private static partial Regex AnchorRegex();

    /// <summary>"tel:0850…", "mailto:…" ve WhatsApp sohbet bağlantısındaki numara.</summary>
    [GeneratedRegex(@"^(?:tel:|mailto:|https?://(?:wa\.me/|(?:api|web)\.whatsapp\.com/send/?\?(?:[^#]*&)?phone=))(?<value>[^?&#]+)", RegexOptions.IgnoreCase, RegexTimeout)]
    private static partial Regex ContactRegex();

    [GeneratedRegex(@"<(a|span)\b[^>]*?(?:data-cfemail=""|/cdn-cgi/l/email-protection#)(?<code>[0-9a-f]+)""[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline, RegexTimeout)]
    private static partial Regex ProtectedEmailRegex();

    [GeneratedRegex("<[^>]+>", RegexOptions.None, RegexTimeout)]
    private static partial Regex TagRegex();

    /// <summary>Satır sonu sayılan diğer kapanışlar; ötekileri StorefrontHtmlText tanır.</summary>
    [GeneratedRegex(@"</(?:section|article|header|footer|main|nav|ul|ol|dl|dt|dd|table|summary|details|button|label|option|address)\s*>", RegexOptions.IgnoreCase, RegexTimeout)]
    private static partial Regex BlockRegex();

    [GeneratedRegex(@"<title[^>]*>([^<]*)</title>", RegexOptions.IgnoreCase, RegexTimeout)]
    private static partial Regex TitleRegex();
}
