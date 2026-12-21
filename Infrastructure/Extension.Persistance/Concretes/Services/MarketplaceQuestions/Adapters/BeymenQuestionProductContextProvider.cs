using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Application.Helpers.SizeAdvice;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.MarketplaceQuestions;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions.Adapters;

/// <summary>
/// Beymen sorusunun ürününü (model kodu; yoksa barkod) ürün listesinden okuyup AI'a verilecek özete çevirir: ad, marka,
/// kategori, cinsiyet, açıklama, renk / beden stok durumu. Beymen'de her ürün kaydı tek seçenektir (renk + beden); model
/// kodu modelin bütün seçeneklerini getirir. Stok adedi verilmez; yalnız stokta / tükendi bilgisi geçer.
/// </summary>
public sealed class BeymenQuestionProductContextProvider(IBeymenService beymenService) : IMarketplaceQuestionProductContextProvider
{
    // Uzun açıklamalar modelin bağlamını doldurmasın; ölçü tablosu genelde ilk paragraflardadır.
    private const int MaxDescriptionLength = 3000;
    /// <summary>Beden hesabı için okunan metin: ölçüler açıklamanın sonunda da olabilir.</summary>
    private const int MaxSizeDescriptionLength = 20000;

    // Beymen ürün durumları (GET /products status): satıştakiler dışındakiler müşteriye "satışta değil" diye geçer.
    private const string OnSale = "OnSale";
    private const string OutOfStock = "OutOfStock";

    public string ProviderCode => "beymen";

    public async Task<MarketplaceQuestionProductContext?> GetProductContextAsync(Guid companyId, string? productCode, string? barcode, CancellationToken cancellationToken = default)
    {
        List<BeymenCatalogProduct> products = [];
        if (!string.IsNullOrWhiteSpace(productCode))
            products = await beymenService.GetProductsByProductCodeAsync(companyId, productCode.Trim(), cancellationToken);
        if (products.Count == 0 && !string.IsNullOrWhiteSpace(barcode))
            products = await beymenService.GetProductsByBarcodeAsync(companyId, barcode.Trim(), cancellationToken);

        if (products.Count == 0)
            return null;

        return new MarketplaceQuestionProductContext(
            Format(products),
            ToSizeProduct(products),
            products.Select(p => p.Gender?.Name?.Trim()).FirstOrDefault(g => !string.IsNullOrEmpty(g)),
            Barcodes: products
                .Select(p => p.Barcode?.Trim())
                .Where(b => !string.IsNullOrEmpty(b))
                .Select(b => b!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList());
    }

    private static SizeAdviceProduct ToSizeProduct(List<BeymenCatalogProduct> products)
    {
        var first = products[0];
        var variants = products
            .Where(IsListed)
            .Select(p => new SizeAdviceVariant(VariantLabel(p), IsInStock(p) != false))
            .ToList();

        return new SizeAdviceProduct(
            first.Name,
            first.Category?.Name,
            MarketplaceProductText.ToPlainText(Description(products), MaxSizeDescriptionLength),
            variants);
    }

    private static string Format(List<BeymenCatalogProduct> products)
    {
        var first = products[0];
        var text = new StringBuilder();

        text.AppendLine($"Ürün: {first.Name} (model kodu: {first.ModelCode})");
        if (first.Brand?.Name is { Length: > 0 } brand)
            text.AppendLine($"Marka: {brand}");
        if (first.Category?.Name is { Length: > 0 } category)
            text.AppendLine($"Kategori: {category}");
        if (first.Gender?.Name is { Length: > 0 } gender)
            text.AppendLine($"Cinsiyet: {gender}");

        var description = MarketplaceProductText.ToPlainText(Description(products), MaxDescriptionLength);
        if (description.Length > 0)
            text.AppendLine($"Açıklama: {description}");

        text.AppendLine("Renk / beden durumu:");
        foreach (var color in products.GroupBy(ColorLabel, StringComparer.OrdinalIgnoreCase))
        {
            var sizes = color.Select(p => $"{SizeLabel(p)} ({StockLabel(p)})").ToList();
            text.AppendLine($"- {color.Key}: {string.Join(", ", sizes)}");
        }

        return text.ToString().TrimEnd();
    }

    // Seçenekler aynı modelin kayıtları olduğundan açıklama çoğunlukla aynıdır; boş olmayan ilki alınır.
    private static string? Description(List<BeymenCatalogProduct> products) =>
        products.Select(p => p.Description).FirstOrDefault(d => !string.IsNullOrWhiteSpace(d));

    private static string ColorLabel(BeymenCatalogProduct product) =>
        product.PlatformColor?.Name?.Trim() is { Length: > 0 } color ? color
        : product.MerchantColorCode?.Trim() is { Length: > 0 } code ? code
        : "Renk belirtilmemiş";

    private static string SizeLabel(BeymenCatalogProduct product) =>
        product.Size?.Name?.Trim() is { Length: > 0 } size ? size : "tek beden";

    private static string VariantLabel(BeymenCatalogProduct product) => $"{ColorLabel(product)} / {SizeLabel(product)}";

    /// <summary>Satışta olan ya da yalnız stoğu biten seçenek; onay bekleyen / satıştan kalkan seçenek beden hesabına girmez.</summary>
    private static bool IsListed(BeymenCatalogProduct product) =>
        string.IsNullOrWhiteSpace(product.Status)
        || string.Equals(product.Status, OnSale, StringComparison.OrdinalIgnoreCase)
        || string.Equals(product.Status, OutOfStock, StringComparison.OrdinalIgnoreCase);

    /// <summary>Stokta mı; bilinmiyorsa null.</summary>
    private static bool? IsInStock(BeymenCatalogProduct product)
    {
        if (string.Equals(product.Status, OutOfStock, StringComparison.OrdinalIgnoreCase))
            return false;
        return product.Stock?.Count is { } count ? count > 0 : null;
    }

    private static string StockLabel(BeymenCatalogProduct product)
    {
        if (!IsListed(product))
            return "satışta değil";

        return IsInStock(product) switch
        {
            true => "stokta",
            false => "tükendi",
            null => "stok bilgisi yok"
        };
    }
}
