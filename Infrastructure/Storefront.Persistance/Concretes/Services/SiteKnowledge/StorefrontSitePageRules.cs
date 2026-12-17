using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SiteKnowledge;

/// <summary>
/// Sitenin bağlantıları içinden bilgi sayfalarını seçer. Sayfa adresindeki ve bağlantının üzerindeki kelimelere bakar;
/// ziyaretçinin en çok sorduğu konular öndedir. Ürün satan sitede mağaza konuları (iade, kargo, sık sorulan sorular),
/// hizmet / yazılım sitesinde firmanın işini anlatan sayfalar (hizmetler, fiyatlar, özellikler, süreç) seçilir. Yeni konu
/// <see cref="StoreTopics"/> ya da <see cref="BusinessTopics"/>'e eklenir.
/// </summary>
internal static partial class StorefrontSitePageRules
{
    /// <summary>Konunun önceliği ve adreste / yazıda aranan kelimeleri (StorefrontSearchText.Normalize biçiminde).</summary>
    private static readonly (int Priority, Regex Words)[] StoreTopics =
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

    private static readonly (int Priority, Regex Words)[] BusinessTopics =
    [
        (10, OfferWords()),
        (10, PricingWords()),
        (9, HelpWords()),
        (8, AboutWords()),
        (8, ContactWords()),
        (7, ProcessWords()),
        (7, ReferenceWords()),
        (6, GuideWords()),
        (5, PaymentWords()),
        (5, ReturnWords()),
        (3, ContractWords()),
    ];

    /// <summary>
    /// Hizmet / yazılım sitesinde konusu adından anlaşılmayan sayfa ("/web-tasarim", "/muhasebe-programi"): çoğu zaman tek bir
    /// hizmetin ya da özelliğin sayfasıdır, konulu sayfalardan sonra okunur. Ürün satan sitede bu sayfalar kategoridir, okunmaz.
    /// </summary>
    private const int UntitledPagePriority = 2;

    /// <summary>Blog yazısı: yer kalırsa en son okunur (yalnız hizmet / yazılım sitesinde).</summary>
    private const int PostPriority = 1;

    /// <summary>Bilgi sayfaları, önemine göre; aynı önemdekiler bağlantının sırasıyla (önce menü). Aynı sayfa bir kez döner.</summary>
    public static IReadOnlyList<Uri> Select(Uri site, IEnumerable<StorefrontSiteLink> links, bool isStore)
    {
        var language = LanguageOf(site);
        return links
            .Where(l => StorefrontSiteAddress.IsSameSite(site, l.Url) && LanguageOf(l.Url) == language)
            .Select(l => (l.Url, Key: StorefrontSiteAddress.PageKey(l.Url), Priority: PriorityOf(l, isStore)))
            .Where(l => l.Key.Length > 0 && l.Priority > 0)
            .GroupBy(l => l.Key)
            .Select(g => g.MaxBy(l => l.Priority))
            .OrderByDescending(l => l.Priority)
            .Select(l => l.Url)
            .ToList();
    }

    private static int PriorityOf(StorefrontSiteLink link, bool isStore)
    {
        var path = Uri.UnescapeDataString(link.Url.AbsolutePath);
        if (FileRegex().IsMatch(path))
            return 0;

        var words = StorefrontSearchText.Normalize($"{path} {link.Text}");
        if (ExcludedWords().IsMatch(words) || (isStore && StoreExcludedWords().IsMatch(words)))
            return 0;

        var topic = (isStore ? StoreTopics : BusinessTopics).Where(t => t.Words.IsMatch(words)).Select(t => t.Priority).DefaultIfEmpty(0).Max();
        if (topic > 0 || isStore)
            return topic;
        if (PostWords().IsMatch(words))
            return PostPriority;
        // Sorgulu adres (arama, sayfalama, dil seçimi) içerik sayfası değildir.
        return string.IsNullOrEmpty(link.Url.Query) ? UntitledPagePriority : 0;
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

    [GeneratedRegex(@"\b(iletisim|bize ulasin|magazalar\w*|magazamiz|subeler\w*|ofislerimiz|showroom|contact|stores)\b")]
    private static partial Regex ContactWords();

    [GeneratedRegex(@"\b(odeme|taksit\w*|havale|payments?)\b")]
    private static partial Regex PaymentWords();

    [GeneratedRegex(@"\b(beden (?:tablo|rehber|olcu)\w*|olcu tablo\w*|size (?:guide|chart)|garanti\w*|warranty|(?:yikama|bakim) (?:talimat|oneri|kilavuz)\w*)\b")]
    private static partial Regex CareWords();

    [GeneratedRegex(@"\b(hakkimizda|hakkinda|biz kimiz|kurumsal|about|toptan satis|wholesale|franchise|bayilik|sadakat\w*|hediye (?:paket|cek|kart)\w*)\b")]
    private static partial Regex AboutWords();

    [GeneratedRegex(@"\b(satis sozlesmesi|mesafeli|on bilgilendirme|terms)\b")]
    private static partial Regex ContractWords();

    /// <summary>Firmanın sattığı iş: hizmetler, çözümler, yazılımın özellikleri ve bağlandığı sistemler.</summary>
    [GeneratedRegex(@"\b(hizmet\w*|cozum\w*|urunler\w*|urunumuz|ozellik\w*|entegrasyon\w*|modul\w*|uygulamalar\w*|services?|solutions?|products?|features?|integrations?)\b")]
    private static partial Regex OfferWords();

    [GeneratedRegex(@"\b(fiyat\w*|ucret\w*|paket\w*|tarife\w*|abonelik\w*|lisans\w*|pricing|prices?|plans?|packages?)\b")]
    private static partial Regex PricingWords();

    /// <summary>Nasıl çalışıldığı ve nasıl başlanacağı: süreç, randevu, demo, deneme, eğitim programları.</summary>
    [GeneratedRegex(@"\b(nasil calisir\w*|surec\w*|calisma sekl\w*|randevu\w*|demo\w*|deneme\w*|ucretsiz dene\w*|egitim\w*|kurs\w*|programlar\w*|how it works|onboarding|trial)\b")]
    private static partial Regex ProcessWords();

    [GeneratedRegex(@"\b(referans\w*|musterilerimiz|musteri hikaye\w*|basari hikaye\w*|sektorler\w*|projeler\w*|projelerimiz|portfolyo|portfolio|case stud\w*|references?|customers|clients)\b")]
    private static partial Regex ReferenceWords();

    /// <summary>Yazılımın kullanım kılavuzu ve yardım belgeleri.</summary>
    [GeneratedRegex(@"\b(dokuman\w*|dokumantasyon|kilavuz\w*|kullanim rehber\w*|nasil yapilir|bilgi bankasi|docs|documentation|guides?|tutorials?|knowledge base)\b")]
    private static partial Regex GuideWords();

    [GeneratedRegex(@"\b(blog\w*|makale\w*|haberler\w*|yazilar\w*|news|articles?|insights?)\b")]
    private static partial Regex PostWords();

    /// <summary>Ziyaretçinin sormadığı uzun yasal metinler, üyelik ve sipariş işlem sayfaları, iş ilanları.</summary>
    [GeneratedRegex(@"\b(gizlilik|kvkk|cerez\w*|cookies?|privacy|aydinlatma|kisisel veri\w*|ticari elektronik|kariyer|careers?|giris|login|uye ol|kayit ol|register|sign (?:in|up)|sepet\w*|cart|checkout|hesabim|account|siparis ?takip\w*|order tracking|sifre\w*|password|favori\w*)\b")]
    private static partial Regex ExcludedWords();

    /// <summary>Ürün satan sitede üyelik metinleri ve blog da okunmaz; hizmet / yazılım sitesinde "üyelik" bir paket adıdır.</summary>
    [GeneratedRegex(@"\b(uyelik|blog)\b")]
    private static partial Regex StoreExcludedWords();

    [GeneratedRegex(@"\.(?:jpe?g|png|gif|webp|svg|pdf|zip|docx?|xlsx?|mp4|css|js|xml)$", RegexOptions.IgnoreCase)]
    private static partial Regex FileRegex();

    [GeneratedRegex(@"^/(tr|en|de|fr|ar|ru|es|it|nl)(?:/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex LanguageRegex();
}
