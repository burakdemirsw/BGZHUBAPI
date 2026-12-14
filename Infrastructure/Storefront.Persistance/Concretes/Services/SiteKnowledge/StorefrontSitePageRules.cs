using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SiteKnowledge;

/// <summary>
/// Sitenin bağlantıları içinden bilgi sayfalarını seçer. Sayfa adresindeki ve bağlantının üzerindeki kelimelere bakar;
/// müşterinin en çok sorduğu konular (iade, kargo, sık sorulan sorular) öndedir. Yeni konu <see cref="Topics"/>'e eklenir.
/// </summary>
internal static partial class StorefrontSitePageRules
{
    /// <summary>Konunun önceliği ve adreste / yazıda aranan kelimeleri (StorefrontSearchText.Normalize biçiminde).</summary>
    private static readonly (int Priority, Regex Words)[] Topics =
    [
        (10, ReturnWords()),
        (10, ShippingWords()),
        (9, HelpWords()),
        (8, ContactWords()),
        (7, PaymentWords()),
        (6, CareWords()),
        (5, AboutWords()),
        (3, ContractWords()),
    ];

    /// <summary>Bilgi sayfaları, önemine göre; aynı sayfa bir kez döner.</summary>
    public static IReadOnlyList<Uri> Select(Uri site, IEnumerable<StorefrontSiteLink> links)
    {
        var language = LanguageOf(site);
        return links
            .Where(l => StorefrontSiteAddress.IsSameSite(site, l.Url) && LanguageOf(l.Url) == language)
            .Select(l => (l.Url, Key: StorefrontSiteAddress.PageKey(l.Url), Priority: PriorityOf(l)))
            .Where(l => l.Key.Length > 0 && l.Priority > 0)
            .GroupBy(l => l.Key)
            .Select(g => g.MaxBy(l => l.Priority))
            .OrderByDescending(l => l.Priority)
            .Select(l => l.Url)
            .ToList();
    }

    private static int PriorityOf(StorefrontSiteLink link)
    {
        var path = Uri.UnescapeDataString(link.Url.AbsolutePath);
        if (FileRegex().IsMatch(path))
            return 0;

        var words = StorefrontSearchText.Normalize($"{path} {link.Text}");
        if (ExcludedWords().IsMatch(words))
            return 0;
        return Topics.Where(t => t.Words.IsMatch(words)).Select(t => t.Priority).DefaultIfEmpty(0).Max();
    }

    /// <summary>"/en/returns" gibi çeviri sayfaları ikinci kez okunmasın diye adresin dili; yazmıyorsa boş.</summary>
    private static string LanguageOf(Uri address)
        => LanguageRegex().Match(address.AbsolutePath) is { Success: true } match ? match.Groups[1].Value.ToLowerInvariant() : string.Empty;

    [GeneratedRegex(@"\b(iade\w*|degisim\w*|cayma|returns?|refunds?|exchanges?)\b")]
    private static partial Regex ReturnWords();

    /// <summary>"kargo pantolon" bir giyim kategorisidir.</summary>
    [GeneratedRegex(@"\b(kargo(?! (?:pantolon|sort|cep|jean|esofman|etek|yelek))\w*|teslimat\w*|shipping|delivery)\b")]
    private static partial Regex ShippingWords();

    [GeneratedRegex(@"\b(sss|sikca sorulan\w*|sik sorulan\w*|sorular|yardim|destek|musteri hizmet\w*|islem rehberi|faqs?|help|support)\b")]
    private static partial Regex HelpWords();

    [GeneratedRegex(@"\b(iletisim|bize ulasin|magazalar\w*|magazamiz|subeler\w*|showroom|contact|stores)\b")]
    private static partial Regex ContactWords();

    [GeneratedRegex(@"\b(odeme|taksit\w*|havale|payments?)\b")]
    private static partial Regex PaymentWords();

    [GeneratedRegex(@"\b(beden (?:tablo|rehber|olcu)\w*|olcu tablo\w*|size (?:guide|chart)|garanti\w*|warranty|(?:yikama|bakim) (?:talimat|oneri|kilavuz)\w*)\b")]
    private static partial Regex CareWords();

    [GeneratedRegex(@"\b(hakkimizda|hakkinda|biz kimiz|kurumsal|about|toptan satis|wholesale|franchise|bayilik|sadakat\w*|hediye (?:paket|cek|kart)\w*)\b")]
    private static partial Regex AboutWords();

    [GeneratedRegex(@"\b(satis sozlesmesi|mesafeli|on bilgilendirme|terms)\b")]
    private static partial Regex ContractWords();

    /// <summary>Müşterinin sormadığı uzun yasal metinler, üyelik ve sipariş işlem sayfaları.</summary>
    [GeneratedRegex(@"\b(gizlilik|kvkk|cerez\w*|cookies?|privacy|aydinlatma|kisisel veri\w*|uyelik|ticari elektronik|kariyer|giris|login|uye ol|kayit ol|register|sepet\w*|cart|checkout|hesabim|account|siparis ?takip\w*|order tracking|sifre\w*|password|favori\w*|blog)\b")]
    private static partial Regex ExcludedWords();

    [GeneratedRegex(@"\.(?:jpe?g|png|gif|webp|svg|pdf|zip|docx?|xlsx?|mp4|css|js|xml)$", RegexOptions.IgnoreCase)]
    private static partial Regex FileRegex();

    [GeneratedRegex(@"^/(tr|en|de|fr|ar|ru|es|it|nl)(?:/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex LanguageRegex();
}
