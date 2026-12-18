using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Application.Helpers.SizeAdvice;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Services.MarketplaceQuestions;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>
/// Soru &amp; Cevap'ın Ürün Bilgisi ayarı: pazaryeri sorusunun ürününü şirketin sitesinden okur. Ürün sitenin kendisinde barkodla,
/// bulunamazsa stok koduyla aranır (<see cref="IStorefrontProductLookupProvider"/>; ürün dizini gerekmez, Web Sitesi AI Asistanı
/// kullanılmasa da çalışır) ve açıklamasıyla canlı okunur. Fiyat AI'a verilmez: pazaryerindeki fiyat farklıdır.
/// </summary>
public sealed class MarketplaceQuestionSiteProductReader(
    IStorefrontReferenceRepository referenceRepository,
    IEnumerable<IStorefrontProductLookupProvider> lookupProviders,
    IEnumerable<IStorefrontCatalogProvider> catalogProviders) : IMarketplaceQuestionSiteProductReader
{
    /// <summary>AI'a giden açıklama; ölçü tablosu genelde ilk paragraflardadır (pazaryeri ürününün sınırıyla aynı).</summary>
    private const int MaxDescriptionLength = 3000;

    /// <summary>Beden hesabı için okunan metin: ölçüler açıklamanın sonunda da olabilir.</summary>
    private const int MaxSizeDescriptionLength = 20000;

    /// <summary>Denenen en fazla barkod; her biri siteye bir istektir. Aynı ürünün barkodları genelde ilkinde bulunur.</summary>
    private const int MaxBarcodeTries = 2;

    /// <summary>AI'a yazılan en fazla renk / beden seçeneği.</summary>
    private const int MaxVariantsInText = 80;

    /// <inheritdoc />
    public async Task<IReadOnlyList<MarketplaceQuestionSiteOption>> GetSitesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var codes = lookupProviders.Select(p => p.ProviderCode).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (codes.Count == 0)
            return [];

        return (await referenceRepository.GetSourceExtensionsAsync(companyId, codes, cancellationToken))
            .Select(s => new MarketplaceQuestionSiteOption(s.CompanyExtensionId, s.Code, s.Name, s.IsEnabled))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionSiteProduct?> FindProductAsync(
        Guid companyId, Guid companyExtensionId, MarketplaceQuestionSiteProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var site = (await GetSitesAsync(companyId, cancellationToken)).FirstOrDefault(s => s.CompanyExtensionId == companyExtensionId);
        if (site is not { IsEnabled: true } || FindProvider(lookupProviders, site.ProviderCode, p => p.ProviderCode) is not { } lookup)
            return null;

        var product = await LookupAsync(companyId, lookup, query, cancellationToken);
        if (product is null)
            return null;

        // Barkod / stok koduyla arama açıklamayı taşımayabilir (Ticimax); ürün açıklamasıyla yeniden okunur.
        if (string.IsNullOrWhiteSpace(product.DescriptionHtml)
            && FindProvider(catalogProviders, site.ProviderCode, p => p.ProviderCode) is { } catalog)
            product = await catalog.GetProductAsync(companyId, product.ExternalProductId, cancellationToken) ?? product;

        return new MarketplaceQuestionSiteProduct(Format(product), ToSizeProduct(product));
    }

    private static async Task<StorefrontCatalogProductModel?> LookupAsync(
        Guid companyId, IStorefrontProductLookupProvider lookup, MarketplaceQuestionSiteProductQuery query, CancellationToken cancellationToken)
    {
        foreach (var barcode in query.Barcodes.Where(b => !string.IsNullOrWhiteSpace(b)).Take(MaxBarcodeTries))
        {
            var byBarcode = await lookup.FindProductAsync(
                companyId, new StorefrontProductLookup(StorefrontProductLookupKind.Barcode, barcode.Trim()), cancellationToken);
            if (byBarcode is not null)
                return byBarcode;
        }

        return string.IsNullOrWhiteSpace(query.ProductCode)
            ? null
            : await lookup.FindProductAsync(
                companyId, new StorefrontProductLookup(StorefrontProductLookupKind.StockCode, query.ProductCode.Trim()), cancellationToken);
    }

    private static T? FindProvider<T>(IEnumerable<T> providers, string code, Func<T, string> codeOf) where T : class
        => providers.FirstOrDefault(p => string.Equals(codeOf(p), code, StringComparison.OrdinalIgnoreCase));

    /// <summary>Ad, marka, kategori, açıklama ve sitedeki renk / beden durumu; satıştaki seçenekler yazılır.</summary>
    private static string Format(StorefrontCatalogProductModel product)
    {
        var text = new StringBuilder();
        text.AppendLine($"Ürün: {product.Name}{(product.IsActive ? string.Empty : " (sitede satışta değil)")}");
        if (!string.IsNullOrWhiteSpace(product.Brand))
            text.AppendLine($"Marka: {product.Brand}");
        if (!string.IsNullOrWhiteSpace(product.Category))
            text.AppendLine($"Kategori: {product.Category}");

        if (StorefrontHtmlText.ToPlainText(product.DescriptionHtml, MaxDescriptionLength) is { } description)
            text.AppendLine($"Açıklama: {description}");

        var variants = product.ActiveVariants.Take(MaxVariantsInText).Select(v => $"{v.Label} ({(v.IsAvailable ? "stokta" : "tükendi")})").ToList();
        if (variants.Count > 0)
            text.AppendLine($"Sitedeki renk / beden durumu: {string.Join(", ", variants)}");

        return text.ToString().TrimEnd();
    }

    private static SizeAdviceProduct ToSizeProduct(StorefrontCatalogProductModel product)
        => new(
            product.Name,
            product.Category,
            StorefrontHtmlText.ToPlainText(product.DescriptionHtml, MaxSizeDescriptionLength),
            product.ActiveVariants.Select(v => new SizeAdviceVariant(v.Label, v.IsAvailable)).ToList());
}
