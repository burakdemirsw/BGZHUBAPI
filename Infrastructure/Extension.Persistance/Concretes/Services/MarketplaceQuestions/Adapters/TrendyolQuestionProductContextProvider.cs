using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Application.Helpers.SizeAdvice;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.MarketplaceQuestions;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions.Adapters;

/// <summary>
/// Trendyol sorusunun ürününü (productMainId; yoksa barkod) onaylı ürün içeriğinden ve V2 stok listesinden okuyup
/// AI'a verilecek özete çevirir: başlık, açıklama (beden ölçüleri çoğunlukla buradadır), özellikler, renk / beden stok durumu.
/// Beden hesabı için aynı ürünü yapılandırılmış olarak da döner.
/// Stok adedi verilmez; yalnızca stokta / tükendi bilgisi geçer.
/// </summary>
public sealed partial class TrendyolQuestionProductContextProvider(ITrendyolService trendyolService) : IMarketplaceQuestionProductContextProvider
{
    // Uzun açıklamalar modelin bağlamını doldurmasın; ölçü tablosu genelde ilk paragraflardadır.
    private const int MaxDescriptionLength = 3000;
    /// <summary>Beden hesabı için okunan metin: ölçüler açıklamanın sonunda da olabilir.</summary>
    private const int MaxSizeDescriptionLength = 20000;
    private const int InventoryPageSize = 100;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public string ProviderCode => "trendyol";

    public async Task<MarketplaceQuestionProductContext?> GetProductContextAsync(Guid companyId, string? productCode, string? barcode, CancellationToken cancellationToken = default)
    {
        TrendyolApprovedProductResponse? products = null;
        if (!string.IsNullOrWhiteSpace(productCode))
            products = await trendyolService.GetApprovedProductsByProductCodeAsync(companyId, productCode.Trim(), cancellationToken: cancellationToken);
        else if (!string.IsNullOrWhiteSpace(barcode))
            products = await trendyolService.GetApprovedProductsByBarcodeAsync(companyId, barcode.Trim(), cancellationToken);

        var contents = products?.Content ?? [];
        if (contents.Count == 0)
            return null;

        var stockByBarcode = await GetStockByBarcodeAsync(companyId, contents[0].ProductMainId, cancellationToken);
        return new MarketplaceQuestionProductContext(
            Format(contents, stockByBarcode),
            ToSizeProduct(contents, stockByBarcode),
            FindAttribute(contents, "cinsiyet"));
    }

    /// <summary>
    /// Beden hesabının ürünü. Kalıp ve esneklik Trendyol'da açıklama yerine özellikte yazabilir ("Kalıp: Bol"); hesap
    /// açıklamadaki "bol kalıp" yazımını okuduğu için açıklamanın sonuna eklenir.
    /// </summary>
    private static SizeAdviceProduct ToSizeProduct(List<TrendyolApprovedProduct> contents, Dictionary<string, int> stockByBarcode)
    {
        var first = contents[0];
        var description = new StringBuilder(ToPlainText(first.Description, MaxSizeDescriptionLength));
        if (FindAttribute(contents, "kalıp") is { } fit)
            description.Append('\n').Append(fit).Append(" kalıp");

        var variants = contents
            .SelectMany(c => c.Variants)
            .Where(v => v.IsOnSale != false)
            .Select(v => new SizeAdviceVariant(VariantLabel(v), v.Barcode is null || !stockByBarcode.TryGetValue(v.Barcode, out var quantity) || quantity > 0))
            .ToList();
        return new SizeAdviceProduct(first.Title, first.Category?.Name, description.ToString(), variants);
    }

    private static string? FindAttribute(List<TrendyolApprovedProduct> contents, string name) =>
        contents
            .SelectMany(c => c.Attributes)
            .Where(a => a.AttributeName?.Trim().ToLower(Turkish) == name)
            .Select(AttributeValue)
            .FirstOrDefault(v => !string.IsNullOrEmpty(v));

    private async Task<Dictionary<string, int>> GetStockByBarcodeAsync(Guid companyId, string? productMainId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(productMainId))
            return [];

        var inventory = await trendyolService.GetProductsInventoryAndPriceAsync(
            companyId, new TrendyolProductInventoryQuery(ProductCode: productMainId, Size: InventoryPageSize), cancellationToken);

        return (inventory?.Content ?? [])
            .SelectMany(c => c.Variants)
            .Where(v => !string.IsNullOrWhiteSpace(v.Barcode))
            .GroupBy(v => v.Barcode!)
            .ToDictionary(g => g.Key, g => g.Max(v => v.Quantity ?? 0));
    }

    private static string Format(List<TrendyolApprovedProduct> contents, Dictionary<string, int> stockByBarcode)
    {
        var first = contents[0];
        var text = new StringBuilder();

        text.AppendLine($"Ürün: {first.Title} (model kodu: {first.ProductMainId})");
        if (first.Brand?.Name is { Length: > 0 } brand)
            text.AppendLine($"Marka: {brand}");
        if (first.Category?.Name is { Length: > 0 } category)
            text.AppendLine($"Kategori: {category}");

        var attributes = contents
            .SelectMany(c => c.Attributes)
            .Select(a => (Name: a.AttributeName?.Trim(), Value: AttributeValue(a)))
            .Where(a => !string.IsNullOrEmpty(a.Name) && !string.IsNullOrEmpty(a.Value) && !IsColorAttribute(a.Name))
            .GroupBy(a => a.Name!, StringComparer.OrdinalIgnoreCase)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(a => a.Value).Distinct(StringComparer.OrdinalIgnoreCase))}")
            .ToList();
        if (attributes.Count > 0)
            text.AppendLine($"Özellikler: {string.Join("; ", attributes)}");

        var description = ToPlainText(first.Description, MaxDescriptionLength);
        if (description.Length > 0)
            text.AppendLine($"Açıklama: {description}");

        text.AppendLine("Renk / beden durumu:");
        foreach (var content in contents)
        {
            var sizes = content.Variants
                .Select(v => $"{VariantLabel(v)} ({StockLabel(v, stockByBarcode)})")
                .ToList();
            text.AppendLine($"- {ColorLabel(content)}: {(sizes.Count > 0 ? string.Join(", ", sizes) : "varyant bilgisi yok")}");
        }

        return text.ToString().TrimEnd();
    }

    private static string ColorLabel(TrendyolApprovedProduct content) =>
        content.Attributes
            .Where(a => IsColorAttribute(a.AttributeName))
            .Select(AttributeValue)
            .FirstOrDefault(v => !string.IsNullOrEmpty(v))
        ?? content.Title
        ?? "Renk belirtilmemiş";

    private static string VariantLabel(TrendyolApprovedProductVariant variant)
    {
        var values = variant.Attributes
            .Select(AttributeValue)
            .Where(v => !string.IsNullOrEmpty(v))
            .ToList();
        return values.Count > 0 ? string.Join(" / ", values) : "tek beden";
    }

    // Stok listesinde barkod yoksa (stok hiç güncellenmemiş) satışta olma bilgisine düşülür.
    private static string StockLabel(TrendyolApprovedProductVariant variant, Dictionary<string, int> stockByBarcode)
    {
        if (variant.IsOnSale == false)
            return "satışta değil";

        if (variant.Barcode is not null && stockByBarcode.TryGetValue(variant.Barcode, out var quantity))
            return quantity > 0 ? "stokta" : "tükendi";

        return "stok bilgisi yok";
    }

    private static string? AttributeValue(TrendyolProductAttribute attribute)
    {
        if (!string.IsNullOrWhiteSpace(attribute.AttributeValue))
            return attribute.AttributeValue.Trim();

        var values = attribute.AttributeValues
            .Select(v => v.AttributeValue?.Trim())
            .Where(v => !string.IsNullOrEmpty(v))
            .ToList();
        return values.Count > 0 ? string.Join(", ", values) : null;
    }

    private static bool IsColorAttribute(string? name) =>
        name is not null && (name.Contains("renk", StringComparison.OrdinalIgnoreCase) || name.Contains("color", StringComparison.OrdinalIgnoreCase));

    private static string ToPlainText(string? html, int maxLength)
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
