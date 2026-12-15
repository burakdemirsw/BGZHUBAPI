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
using SmartAlerts.Persistance.Concretes.Services.Triggers;
using SmartAlerts.Persistance.Context.Configurations;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Services;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>
/// Sitenin ürünlerinin stoğunu ve fiyatını okuyup kaydeder; her ürünün önceki hâliyle birlikte döner (otomasyonlar buna bakar).
/// Bildirilen ürün tek tek, bütün liste ise yalnız site seçilince ya da Ürün listesini yenile'ye basılınca okunur. Hata
/// fırlatır; okuma durumunu çağıran yazar.
/// </summary>
public sealed class SmartAlertProductReader(
    IEnumerable<IStorefrontCatalogProvider> catalogProviders,
    IEnumerable<IStorefrontProductLookupProvider> lookupProviders,
    ISmartAlertProductRepository productRepository,
    IMarketplaceCredentialProvider credentialProvider)
{
    /// <summary>Bir tam okumada okunan en fazla sayfa.</summary>
    private const int MaxPages = 300;

    private const int PageSize = 100;

    private readonly Dictionary<string, IStorefrontCatalogProvider> _catalogs =
        catalogProviders.ToDictionary(p => ExtensionCodeNormalizer.Normalize(p.ProviderCode));

    private readonly Dictionary<string, IStorefrontProductLookupProvider> _lookups =
        lookupProviders.ToDictionary(p => ExtensionCodeNormalizer.Normalize(p.ProviderCode));

    /// <summary>
    /// Sitenin bütün ürünlerini okur. Önceden bilinen ve stoğu ya da fiyatı değişen ürünler döner (bildirimi kaçan değişiklik);
    /// ilk kez okunan ürün yalnız kaydedilir. Tam okumada görülmeyen ürün siteden kalkmış sayılır.
    /// </summary>
    internal async Task<SmartAlertProductSyncResult> ReadAllAsync(SmartAlertChannel channel, CancellationToken cancellationToken)
    {
        var provider = _catalogs[channel.ProviderCode];
        var siteUri = await GetSiteUriAsync(channel, cancellationToken);
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var changes = new List<SmartAlertProductChange>();
        var page = 1;
        bool hasNext;
        do
        {
            var current = page;
            var (items, next) = await SmartAlertReadRetry.RunAsync(
                () => provider.GetPageAsync(channel.CompanyId, current, PageSize, cancellationToken), cancellationToken);
            hasNext = next;

            // Okuma sürerken eklenen ürün sayfaları kaydırabilir; aynı ürün iki kez yazılmaz.
            var products = items.Where(p => IsValidId(p.ExternalProductId) && seenIds.Add(p.ExternalProductId)).ToList();
            changes.AddRange((await SaveAsync(channel, products, siteUri, cancellationToken))
                .Where(c => c.Before is { } before && (before.StockDiffers(c.After) || before.PriceDiffers(c.After))));
            page++;
        }
        while (hasNext && page <= MaxPages);

        // Sınıra takılan okuma yarımdır; görülmeyen ürün silinmiş sayılmaz.
        var removedIds = hasNext ? new List<Guid>() : await productRepository.MarkMissingAsRemovedAsync(channel.CompanyExtensionId, seenIds, cancellationToken);
        return new SmartAlertProductSyncResult(seenIds.Count, changes, removedIds);
    }

    /// <summary>Bildirilen ürünleri siteden okur ve kaydeder; sitede bulunamayan ürün atlanır.</summary>
    internal async Task<List<SmartAlertProductChange>> ReadAsync(
        SmartAlertChannel channel, IReadOnlyCollection<StorefrontProductLookup> lookups, CancellationToken cancellationToken)
    {
        if (lookups.Count == 0)
            return [];

        var provider = _lookups[channel.ProviderCode];
        var products = new List<StorefrontCatalogProductModel>();
        foreach (var lookup in lookups)
        {
            var product = await SmartAlertReadRetry.RunAsync(
                () => provider.FindProductAsync(channel.CompanyId, lookup, cancellationToken), cancellationToken);
            if (product is not null && IsValidId(product.ExternalProductId) && products.All(p => p.ExternalProductId != product.ExternalProductId))
                products.Add(product);
        }

        return await SaveAsync(channel, products, await GetSiteUriAsync(channel, cancellationToken), cancellationToken);
    }

    /// <summary>Sitedeki kimliği bilinen ürünlerin kayıt kimlikleri; henüz okunmamış ürün gelmez.</summary>
    internal async Task<Dictionary<string, Guid>> GetIdsAsync(
        SmartAlertChannel channel, IReadOnlyCollection<string> externalProductIds, CancellationToken cancellationToken)
        => externalProductIds.Count == 0
            ? new Dictionary<string, Guid>()
            : (await productRepository.GetForUpdateAsync(channel.CompanyExtensionId, externalProductIds, cancellationToken))
                .ToDictionary(p => p.Key, p => p.Value.Id, StringComparer.OrdinalIgnoreCase);

    private static bool IsValidId(string? externalProductId)
        => externalProductId is { Length: > 0 and <= SmartAlertColumnLengths.ExternalId };

    private async Task<List<SmartAlertProductChange>> SaveAsync(
        SmartAlertChannel channel, List<StorefrontCatalogProductModel> items, Uri? siteUri, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
            return [];

        var now = DateTime.UtcNow;
        var existing = await productRepository.GetForUpdateAsync(
            channel.CompanyExtensionId, items.Select(p => p.ExternalProductId).ToList(), cancellationToken);
        var added = new List<SmartAlertProduct>();
        var changes = new List<SmartAlertProductChange>();
        foreach (var item in items)
        {
            SmartAlertProductSnapshot? before = null;
            if (existing.TryGetValue(item.ExternalProductId, out var product))
            {
                before = SmartAlertProductSnapshot.Of(product);
            }
            else
            {
                product = new SmartAlertProduct
                {
                    Id = Guid.NewGuid(),
                    CompanyId = channel.CompanyId,
                    CompanyExtensionId = channel.CompanyExtensionId,
                    ExternalProductId = item.ExternalProductId,
                    CreatedDate = now
                };
                added.Add(product);
            }

            SmartAlertProductState.Apply(product, item, siteUri, now);
            product.UpdatedDate = now;
            changes.Add(new SmartAlertProductChange(before, product));
        }

        await productRepository.SaveAsync(added, cancellationToken);
        return changes;
    }

    /// <summary>Ürün adresleri göreli gelen sitenin adresi; site bildirmiyorsa null (uyarıda bağlantı gösterilmez).</summary>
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

/// <summary>Tam okumanın sonucu.</summary>
/// <param name="Count">Okunan ürün.</param>
/// <param name="Changes">Önceden bilinen ve stoğu ya da fiyatı değişen ürünler.</param>
/// <param name="RemovedIds">Siteden kalktığı anlaşılan ürünler.</param>
internal sealed record SmartAlertProductSyncResult(int Count, List<SmartAlertProductChange> Changes, List<Guid> RemovedIds);
