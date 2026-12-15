using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Context.Configurations;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Services;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>
/// Sitenin bütün ürünlerinin stoğunu ve fiyatını okur, sipariş satırlarını ürünlere bağlar. Hata fırlatır; okuma durumunu
/// çağıran yazar.
/// </summary>
public sealed class SmartAlertProductReader(
    IEnumerable<IStorefrontCatalogProvider> providers,
    ISmartAlertProductRepository productRepository,
    ISmartAlertOrderRepository orderRepository,
    IMarketplaceCredentialProvider credentialProvider)
{
    private const int PageSize = 100;

    private readonly Dictionary<string, IStorefrontCatalogProvider> _providers = providers.ToDictionary(p => ExtensionCodeNormalizer.Normalize(p.ProviderCode));

    /// <summary>Stok ve fiyatı okunabilen kanal mı (e-ticaret sitesi).</summary>
    internal bool IsSupported(string providerCode) => _providers.ContainsKey(providerCode);

    /// <param name="linesSince">Bu andan sonraki siparişlerin eşleşmemiş satırları ürünlere bağlanır.</param>
    internal async Task<int> ReadAsync(SmartAlertChannel channel, int maxPages, DateTime linesSince, CancellationToken cancellationToken)
    {
        var provider = _providers[channel.ProviderCode];
        var siteUri = await GetSiteUriAsync(channel, cancellationToken);
        var index = new SmartAlertProductIndex();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var page = 1;
        bool hasNext;
        do
        {
            var current = page;
            var (items, next) = await SmartAlertReadRetry.RunAsync(
                () => provider.GetPageAsync(channel.CompanyId, current, PageSize, cancellationToken), cancellationToken);
            hasNext = next;

            // Tarama sürerken eklenen ürün sayfaları kaydırabilir; aynı ürün iki kez yazılmaz.
            var products = items.Where(p => p.ExternalProductId.Length is > 0 and <= SmartAlertColumnLengths.ExternalId && seenIds.Add(p.ExternalProductId)).ToList();
            await SavePageAsync(channel, products, siteUri, cancellationToken);
            foreach (var product in products)
                index.Add(product);
            page++;
        }
        while (hasNext && page <= maxPages);

        // Sınıra takılan tarama yarımdır; görülmeyen ürün silinmiş sayılmaz.
        if (!hasNext)
            await productRepository.MarkMissingAsRemovedAsync(channel.CompanyExtensionId, seenIds, cancellationToken);

        await MatchLinesAsync(channel, index, linesSince, cancellationToken);
        return seenIds.Count;
    }

    private async Task SavePageAsync(
        SmartAlertChannel channel, List<StorefrontCatalogProductModel> products, Uri? siteUri, CancellationToken cancellationToken)
    {
        if (products.Count == 0)
            return;

        var now = DateTime.UtcNow;
        var existing = await productRepository.GetForUpdateAsync(
            channel.CompanyExtensionId, products.Select(p => p.ExternalProductId).ToList(), cancellationToken);
        var added = new List<SmartAlertProduct>();
        foreach (var item in products)
        {
            if (!existing.TryGetValue(item.ExternalProductId, out var product))
            {
                product = new SmartAlertProduct
                {
                    Id = Guid.NewGuid(),
                    CompanyId = channel.CompanyId,
                    CompanyExtensionId = channel.CompanyExtensionId,
                    ExternalProductId = item.ExternalProductId,
                    CreatedDate = now,
                    UpdatedDate = now
                };
                added.Add(product);
            }

            SmartAlertProductState.Apply(product, item, siteUri, now);
        }

        await productRepository.SavePageAsync(added, cancellationToken);
    }

    private async Task MatchLinesAsync(SmartAlertChannel channel, SmartAlertProductIndex index, DateTime since, CancellationToken cancellationToken)
    {
        var lines = await orderRepository.GetUnmatchedLinesAsync(channel.CompanyId, since, cancellationToken);
        if (lines.Count == 0)
            return;

        var ids = await productRepository.GetIdsAsync(channel.CompanyExtensionId, cancellationToken);
        var matches = new Dictionary<Guid, Guid>();
        foreach (var line in lines)
        {
            if (index.Find(line, channel.CompanyExtensionId) is { } externalId && ids.TryGetValue(externalId, out var productId))
                matches[line.LineId] = productId;
        }

        await orderRepository.SetLineProductsAsync(matches, cancellationToken);
    }

    /// <summary>Ürün adresleri göreli gelen sitenin adresi; kanal bildirmiyorsa null (uyarıda bağlantı gösterilmez).</summary>
    private async Task<Uri?> GetSiteUriAsync(SmartAlertChannel channel, CancellationToken cancellationToken)
    {
        if (SmartAlertChannels.Get(channel.ProviderCode).SiteUrlSettingKey is not { } key)
            return null;

        var credentials = await credentialProvider.GetCredentialsAsync(channel.CompanyId, channel.ProviderCode, cancellationToken);
        var text = credentials.Get(key)?.Trim();
        if (string.IsNullOrEmpty(text))
            return null;

        return Uri.TryCreate(text.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? text : $"https://{text}", UriKind.Absolute, out var uri)
            ? uri
            : null;
    }
}

/// <summary>Taranan ürünlerin sipariş satırlarıyla eşleştirme anahtarları.</summary>
internal sealed class SmartAlertProductIndex
{
    private readonly Dictionary<string, string> _byExternalId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _byBarcode = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _byStockCode = new(StringComparer.OrdinalIgnoreCase);

    public void Add(StorefrontCatalogProductModel product)
    {
        var id = product.ExternalProductId;
        _byExternalId[id] = id;
        foreach (var variant in product.Variants)
        {
            // ikas siparişinde ürünün değil varyantın kimliği yazar.
            _byExternalId.TryAdd(variant.ExternalVariantId, id);
            TryAdd(_byStockCode, variant.StockCode, id);
            TryAdd(_byBarcode, variant.Barcode, id);
            foreach (var barcode in variant.Barcodes)
                TryAdd(_byBarcode, barcode, id);
        }
    }

    /// <summary>
    /// Satırın ürünü (sitedeki kimliği). Sitenin kendi siparişi kimlikle, pazaryeri siparişi barkodla, o da yoksa stok
    /// koduyla eşleşir.
    /// </summary>
    public string? Find(SmartAlertUnmatchedLine line, Guid siteExtensionId)
    {
        if (line.CompanyExtensionId == siteExtensionId && line.ExternalProductId is not null
            && _byExternalId.TryGetValue(line.ExternalProductId, out var byId))
            return byId;

        if (line.Barcode is not null && _byBarcode.TryGetValue(line.Barcode, out var byBarcode))
            return byBarcode;

        return line.StockCode is not null && _byStockCode.TryGetValue(line.StockCode, out var byStockCode) ? byStockCode : null;
    }

    private static void TryAdd(Dictionary<string, string> map, string? key, string id)
    {
        if (!string.IsNullOrWhiteSpace(key))
            map.TryAdd(key.Trim(), id);
    }
}
