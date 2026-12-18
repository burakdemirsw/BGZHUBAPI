using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Application.Helpers.SizeAdvice;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.MarketplaceQuestions;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions.Adapters;

/// <summary>
/// Hepsiburada sorusunun ürününü katalogdan ve listing'den (stok) okuyup AI'a verilecek özete çevirir: ad, marka,
/// kategori, özellikler, açıklama, renk / beden stok durumu. Beden hesabı için aynı ürünü yapılandırılmış olarak da döner.
/// <para>
/// Hepsiburada'da her katalog kaydı tek bir seçenektir (renk + beden, <c>renk_variant_property</c> /
/// <c>beden_variant_property</c>); sorudaki ürün kodu (<c>stockCode</c>) o seçeneğin satıcı SKU'sudur. Öteki bedenler
/// soru başına canlı okunur (<see cref="GetFamilyAsync"/>). Okunamazsa özet yine döner ama eksik işaretlenir
/// (<see cref="MarketplaceQuestionProductContext.IsVariantInfoComplete"/>): stok ve beden cevabı onaya kalır, ürün
/// bilgisi ve ölçü cevabı kalmaz. Stok adedi ve fiyat verilmez; yalnızca stokta / tükendi bilgisi geçer.
/// </para>
/// </summary>
public sealed class HepsiburadaQuestionProductContextProvider(
    IHepsiburadaService hepsiburadaService,
    ILogger<HepsiburadaQuestionProductContextProvider> logger) : IMarketplaceQuestionProductContextProvider
{
    // Uzun açıklamalar modelin bağlamını doldurmasın; ölçü tablosu genelde ilk paragraflardadır.
    private const int MaxDescriptionLength = 3000;
    /// <summary>Beden hesabı için okunan metin: ölçüler açıklamanın sonunda da olabilir.</summary>
    private const int MaxSizeDescriptionLength = 20000;
    /// <summary>Listing isteği en fazla 100 kayıt alır.</summary>
    private const int MaxListingSkus = 100;
    /// <summary>
    /// Sorulan stok kodunun iki yanında okunan kod sayısı. Bir rengin bedenleri art arda kod alır (Olcay'da 7 beden:
    /// 66810-66816); pencere sorulan kod nerede durursa dursun 16 bedenlik bloğu kapsar.
    /// </summary>
    private const int NeighborWindow = 15;
    /// <summary>Bedeni için katalog okunan en fazla seçenek; katalog dakikada 120 istek kabul eder.</summary>
    private const int MaxSiblingLookups = 20;
    private const string StockIn = "stokta";
    private const string StockOut = "tükendi";
    private const string NotOnSale = "satışta değil";
    private const string StockUnknown = "stok bilgisi yok";
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    // Hepsiburada katalog durumlarını belgelemez; reddedilmiş / pasif içerenler satışta sayılmaz (WMS aktarımıyla aynı).
    private static readonly string[] InactiveStatusKeywords = ["REJECT", "BLOCK", "PASSIVE", "DELETE", "ARCHIVE"];

    // Özellik adları sadeleştirilmiş hâliyle karşılaştırılır ("UrunAciklamasi", "Ürün Açıklaması" → "urunaciklamasi").
    private static readonly HashSet<string> DescriptionKeys = ["urunaciklamasi", "aciklama", "description"];
    private static readonly string[] ColorKeys = ["renk", "color"];
    private static readonly string[] SizeKeys = ["beden", "numara", "size"];

    /// <summary>
    /// AI'a verilmeyen teknik özellikler: ad ve açıklama ayrı satırdadır; görsel, fiyat / vergi, kimlikler, kargo
    /// ağırlığı (kg / desi; ürünün kendi ağırlığı değildir) ve birimsiz garanti süresi (Hepsiburada'da zorunlu alan,
    /// giyimde de "1" gelir) cevapta yanlış bilgiye yol açar.
    /// </summary>
    private static readonly HashSet<string> HiddenAttributeKeys =
    [
        "urunadi", "marka", "barcode", "barkod", "merchantsku", "stokkodu", "varyantgroupid", "variantgroupid",
        "price", "fiyat", "taxvatrate", "kdv", "stock", "stok", "kg", "desi", "garantisuresi"
    ];
    private static readonly string[] HiddenAttributePrefixes = ["image", "gorsel", "video"];

    public string ProviderCode => "hepsiburada";

    public async Task<MarketplaceQuestionProductContext?> GetProductContextAsync(Guid companyId, string? productCode, string? barcode, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<HepsiburadaCatalogProduct> found = [];
        if (!string.IsNullOrWhiteSpace(productCode))
            found = await hepsiburadaService.GetProductsByProductCodeAsync(companyId, productCode.Trim(), cancellationToken);
        if (found.Count == 0 && !string.IsNullOrWhiteSpace(barcode))
            found = await hepsiburadaService.GetProductsByBarcodeAsync(companyId, barcode.Trim(), cancellationToken);
        if (found.Count == 0)
            return null;

        var asked = found[0];
        var family = await GetFamilyAsync(companyId, asked, cancellationToken);

        return new MarketplaceQuestionProductContext(
            Format(asked, family.Variants, family.Listings, family.IsComplete),
            ToSizeProduct(asked, family.Variants, family.Listings),
            FindAttribute(asked, "cinsiyet"),
            family.IsComplete,
            // Sorulan seçeneğin barkodu önce: sitede aynı ürün önce onunla aranır.
            family.Variants.Prepend(asked)
                .Select(v => v.Barcode?.Trim())
                .Where(b => !string.IsNullOrEmpty(b))
                .Select(b => b!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList());
    }

    /// <summary>Sorulan seçenekle aynı ürün sayfasındaki seçenekler (bedeni sırasıyla) ve stok durumları.</summary>
    private sealed record ProductFamily(
        List<HepsiburadaCatalogProduct> Variants,
        Dictionary<string, HepsiburadaListing>? Listings,
        bool IsComplete);

    /// <summary>
    /// Hepsiburada bir seçenekten öteki seçeneklere giden uç vermez: katalog yalnız barkod / satıcı SKU / HB SKU ile
    /// süzer, <c>variantGroupId</c> filtresini yok sayar; sorunun ürününde de yalnız tek SKU vardır (2026-12-16 denendi).
    /// Bu yüzden stok kodu sayıysa iki yanındaki kodlar tek listing isteğiyle okunur; listing'de aynı Hepsiburada ürün
    /// numarasını (<c>productId</c>) taşıyanlar aynı sayfanın seçenekleridir ve stokları bu yanıttan gelir, bedenleri
    /// katalogdan kod kod okunur. Kod sayı değilse, seçenekler pencerenin kenarına dayanırsa ya da bir okuma başarısız
    /// olursa bilgi eksik sayılır.
    /// </summary>
    private async Task<ProductFamily> GetFamilyAsync(Guid companyId, HepsiburadaCatalogProduct asked, CancellationToken cancellationToken)
    {
        var askedSku = asked.MerchantSku?.Trim();
        if (string.IsNullOrEmpty(askedSku))
            return new ProductFamily([asked], null, false);

        // Renk / beden özelliği olmayan ürün tek seçeneklidir; yalnız kendi stoku okunur.
        var hasVariants = HasVariantAttribute(asked);
        if (!hasVariants || !long.TryParse(askedSku, NumberStyles.None, CultureInfo.InvariantCulture, out var askedNumber))
        {
            var own = await GetListingsAsync(companyId, [askedSku], cancellationToken);
            return new ProductFamily([asked], own, !hasVariants && own is not null);
        }

        var first = Math.Max(0, askedNumber - NeighborWindow);
        var last = askedNumber + NeighborWindow;
        var codes = new List<string>();
        for (var number = first; number <= last; number++)
            codes.Add(FormatSku(number, askedSku));

        var listings = await GetListingsAsync(companyId, codes, cancellationToken);
        if (listings is null || !listings.TryGetValue(askedSku, out var askedListing) || string.IsNullOrWhiteSpace(askedListing.ProductId))
            return new ProductFamily([asked], listings, false);

        var siblings = listings
            .Where(l => string.Equals(l.Value.ProductId?.Trim(), askedListing.ProductId.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(l => (Sku: l.Key, Number: long.TryParse(l.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1))
            .Where(s => s.Number >= 0)
            .OrderBy(s => s.Number)
            .ToList();

        // Blok pencerenin kenarına dayanıyorsa dışarıda kalan beden olabilir.
        var isBounded = (siblings[0].Number > first || first == 0) && siblings[^1].Number < last;
        var isComplete = isBounded && siblings.Count <= MaxSiblingLookups + 1;

        var variants = new List<HepsiburadaCatalogProduct>(siblings.Count);
        foreach (var sibling in siblings.Take(MaxSiblingLookups + 1))
        {
            if (string.Equals(sibling.Sku, askedSku, StringComparison.OrdinalIgnoreCase))
            {
                variants.Add(asked);
                continue;
            }

            // Katalog dakikada 120 istek kabul eder; bedenler sırayla okunur.
            if (await GetCatalogVariantAsync(companyId, sibling.Sku, cancellationToken) is { } variant)
                variants.Add(variant);
            else
                isComplete = false;
        }

        return new ProductFamily(variants, listings, isComplete);
    }

    /// <summary>Tek seçeneğin katalog kaydı (bedeni, rengi, durumu); okunamazsa null.</summary>
    private async Task<HepsiburadaCatalogProduct?> GetCatalogVariantAsync(Guid companyId, string merchantSku, CancellationToken cancellationToken)
    {
        try
        {
            var response = await hepsiburadaService.GetProductsAsync(
                companyId, new HepsiburadaProductQuery(MerchantSku: merchantSku, Size: 10), cancellationToken);
            return response?.Data.FirstOrDefault();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Hepsiburada seçeneğinin katalog kaydı okunamadı. CompanyId={CompanyId} MerchantSku={MerchantSku}", companyId, merchantSku);
            return null;
        }
    }

    /// <summary>Komşu kod sorulan kodun biçimindedir: baştaki sıfırlar korunur ("00123" → "00122").</summary>
    private static string FormatSku(long number, string askedSku)
    {
        var text = number.ToString(CultureInfo.InvariantCulture);
        return askedSku.Length > 1 && askedSku[0] == '0' ? text.PadLeft(askedSku.Length, '0') : text;
    }

    /// <summary>Kodların satış / stok durumu ve Hepsiburada ürün numarası, satıcı SKU'suna göre; okunamazsa null.</summary>
    private async Task<Dictionary<string, HepsiburadaListing>?> GetListingsAsync(
        Guid companyId, IReadOnlyList<string> skus, CancellationToken cancellationToken)
    {
        try
        {
            var response = await hepsiburadaService.GetListingsAsync(
                companyId, new HepsiburadaListingQuery(MerchantSkus: skus.Take(MaxListingSkus).ToList(), Limit: MaxListingSkus), cancellationToken);
            return (response?.Listings ?? [])
                .Where(l => !string.IsNullOrWhiteSpace(l.MerchantSku))
                .GroupBy(l => l.MerchantSku!.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Hepsiburada ürününün stok durumu okunamadı. CompanyId={CompanyId}", companyId);
            return null;
        }
    }

    private static string Format(
        HepsiburadaCatalogProduct asked,
        List<HepsiburadaCatalogProduct> variants,
        Dictionary<string, HepsiburadaListing>? listings,
        bool isComplete)
    {
        var text = new StringBuilder();

        text.AppendLine($"Ürün: {FirstNonEmpty(asked.ProductName) ?? "ad belirtilmemiş"} (stok kodu: {FirstNonEmpty(asked.MerchantSku, asked.HepsiburadaSku)})");
        if (FirstNonEmpty(asked.Brand, FindAttribute(asked, "marka")) is { } brand)
            text.AppendLine($"Marka: {brand}");
        if (!string.IsNullOrWhiteSpace(asked.CategoryName))
            text.AppendLine($"Kategori: {asked.CategoryName.Trim()}");

        var attributes = ProductAttributes(asked)
            .Where(IsDescribable)
            .Select(a => (Name: DisplayName(a.Name!), Value: a.Value!.Trim()))
            .GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Name: g.Key, Value: string.Join(", ", g.Select(a => a.Value).Distinct(StringComparer.OrdinalIgnoreCase))))
            .Select(a => IsCodeName(a.Name) ? a.Value : $"{a.Name}: {a.Value}")
            .ToList();
        if (attributes.Count > 0)
            text.AppendLine($"Özellikler: {string.Join("; ", attributes)}");

        var description = MarketplaceProductText.ToPlainText(FindDescription(asked), MaxDescriptionLength);
        if (description.Length > 0)
            text.AppendLine($"Açıklama: {description}");

        // Sorudaki kod müşterinin açtığı sayfadaki seçeneğindir; bedeni müşterinin bedeni değildir, yalnız renk yazılır.
        if (ColorOf(asked) is { } askedColor)
            text.AppendLine($"Sorunun geldiği renk: {askedColor}");

        text.AppendLine("Renk / beden durumu:");
        foreach (var color in variants.GroupBy(v => ColorOf(v) ?? "Renk belirtilmemiş", StringComparer.OrdinalIgnoreCase))
        {
            var sizes = color.Select(v => $"{SizeOf(v) ?? "tek beden"} ({StockLabel(v, listings)})").ToList();
            text.AppendLine($"- {color.Key}: {string.Join(", ", sizes)}");
        }

        if (!isComplete)
            text.AppendLine("Not: Ürünün bütün renk / beden seçenekleri ya da stok durumu pazaryerinden alınamadı; listede olmayan seçenek için bilgi yok.");

        return text.ToString().TrimEnd();
    }

    /// <summary>
    /// Beden hesabının ürünü: sorunun geldiği rengin satıştaki bedenleri. Kalıp özellikte yazıyorsa ("Kalıp: Bol") hesap
    /// açıklamadaki "bol kalıp" yazımını okuduğu için açıklamanın sonuna eklenir.
    /// </summary>
    private static SizeAdviceProduct ToSizeProduct(
        HepsiburadaCatalogProduct asked,
        List<HepsiburadaCatalogProduct> variants,
        Dictionary<string, HepsiburadaListing>? listings)
    {
        var description = new StringBuilder(MarketplaceProductText.ToPlainText(FindDescription(asked), MaxSizeDescriptionLength));
        if (FindAttribute(asked, "kalip") is { } fit)
            description.Append('\n').Append(fit).Append(" kalıp");

        var askedColor = ColorOf(asked);
        var sizeVariants = variants
            .Where(v => askedColor is null || string.Equals(ColorOf(v), askedColor, StringComparison.OrdinalIgnoreCase))
            .Select(v => (Label: SizeOf(v) ?? VariantLabel(v) ?? "tek beden", Stock: StockLabel(v, listings)))
            .Where(v => v.Stock != NotOnSale)
            .Select(v => new SizeAdviceVariant(v.Label, v.Stock != StockOut))
            .ToList();
        return new SizeAdviceProduct(asked.ProductName, asked.CategoryName, description.ToString(), sizeVariants);
    }

    // Listing'de yoksa (stok hiç girilmemiş) durum bilinmiyor sayılır.
    private static string StockLabel(HepsiburadaCatalogProduct variant, Dictionary<string, HepsiburadaListing>? listings)
    {
        if (IsInactiveStatus(variant.Status))
            return NotOnSale;
        if (listings is null || variant.MerchantSku is null || !listings.TryGetValue(variant.MerchantSku.Trim(), out var listing))
            return StockUnknown;
        if ((listing.AvailableStock ?? 0) <= 0)
            return StockOut;
        return listing.IsSalable == false || listing.IsLocked == true || listing.IsSuspended == true || listing.IsFrozen == true
            ? NotOnSale
            : StockIn;
    }

    private static string? VariantLabel(HepsiburadaCatalogProduct variant)
    {
        var values = new[] { ColorOf(variant), SizeOf(variant) }.OfType<string>().ToList();
        return values.Count > 0 ? string.Join(" / ", values) : null;
    }

    private static string? ColorOf(HepsiburadaCatalogProduct variant) => FindVariantValue(variant, ColorKeys);

    private static string? SizeOf(HepsiburadaCatalogProduct variant) => FindVariantValue(variant, SizeKeys);

    /// <summary>
    /// Renk / beden varyant özelliğidir; bazı kategorilerde ürün özelliği olarak da gelebildiği için onlara da bakılır.
    /// Ürün özelliğinde ad birebir eşleşmelidir: "Beden Tablosu" gibi özellikler beden sayılmaz.
    /// </summary>
    private static string? FindVariantValue(HepsiburadaCatalogProduct variant, string[] keys) =>
        variant.VariantTypeAttributes
            .Where(a => Key(a.Name) is var key && keys.Any(k => key.Contains(k, StringComparison.Ordinal)))
            .Concat(ProductAttributes(variant).Where(a => IsVariantKey(a.Name, keys)))
            .Select(a => a.Value?.Trim())
            .FirstOrDefault(v => !string.IsNullOrEmpty(v));

    /// <summary>"Renk", "renk_variant_property" gibi ad; "Renk Tonu" ya da "Beden Tablosu" değil.</summary>
    private static bool IsVariantKey(string? name, string[] keys)
    {
        var key = Key(name);
        return keys.Any(k => key == k || key == k + "variantproperty");
    }

    private static bool HasVariantAttribute(HepsiburadaCatalogProduct product) =>
        product.VariantTypeAttributes.Any(a => !string.IsNullOrWhiteSpace(a.Value));

    private static string? FindAttribute(HepsiburadaCatalogProduct product, string key) =>
        ProductAttributes(product)
            .Where(a => Key(a.Name) == key)
            .Select(a => a.Value?.Trim())
            .FirstOrDefault(v => !string.IsNullOrEmpty(v));

    private static string? FindDescription(HepsiburadaCatalogProduct product) =>
        !string.IsNullOrWhiteSpace(product.Description)
            ? product.Description
            : ProductAttributes(product)
                .Where(a => DescriptionKeys.Contains(Key(a.Name)))
                .Select(a => a.Value)
                .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static IEnumerable<HepsiburadaProductAttribute> ProductAttributes(HepsiburadaCatalogProduct product) =>
        product.BaseAttributes.Concat(product.ProductAttributes);

    /// <summary>Özellikler satırına girer: açıklama, seçeneği ayıran renk / beden ya da teknik alan değil.</summary>
    private static bool IsDescribable(HepsiburadaProductAttribute attribute)
    {
        var key = Key(attribute.Name);
        return key.Length > 0
            && !string.IsNullOrWhiteSpace(attribute.Value)
            && !DescriptionKeys.Contains(key)
            && !HiddenAttributeKeys.Contains(key)
            && !HiddenAttributePrefixes.Any(p => key.StartsWith(p, StringComparison.Ordinal))
            && !IsVariantKey(attribute.Name, ColorKeys)
            && !IsVariantKey(attribute.Name, SizeKeys);
    }

    /// <summary>Kategori özelliğinin adı bazen kodudur ("00000HP": "Astarlı"); o zaman yalnız değeri yazılır.</summary>
    private static bool IsCodeName(string name) => Key(name).Any(char.IsDigit);

    /// <summary>Katalog anahtar adı gelirse okunur hâle getirilir ("kumas_tipi_variant_property" → "kumas tipi").</summary>
    private static string DisplayName(string name) =>
        name.Replace("_variant_property", string.Empty, StringComparison.OrdinalIgnoreCase).Replace('_', ' ').Trim();

    /// <summary>Karşılaştırma anahtarı: küçük harf, Türkçe harfler sadeleşir, harf ve rakam dışı atılır.</summary>
    private static string Key(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        var text = new StringBuilder(name.Length);
        foreach (var c in name.ToLower(Turkish))
        {
            var folded = c switch
            {
                'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u',
                _ => c
            };
            if (char.IsLetterOrDigit(folded))
                text.Append(folded);
        }
        return text.ToString();
    }

    private static bool IsInactiveStatus(string? status)
    {
        var key = status?.Trim().ToUpperInvariant() ?? string.Empty;
        return key.Length > 0 && InactiveStatusKeywords.Any(k => key.Contains(k, StringComparison.Ordinal));
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.Select(v => v?.Trim()).FirstOrDefault(v => !string.IsNullOrEmpty(v));
}
