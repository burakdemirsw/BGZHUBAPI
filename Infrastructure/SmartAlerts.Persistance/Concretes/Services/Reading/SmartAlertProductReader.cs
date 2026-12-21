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
/// Sitenin ürünlerinin ve varyasyonlarının (beden / renk) stoğunu, ürünlerin fiyatını okuyup kaydeder; her ürünün önceki hâliyle
/// birlikte döner (otomasyonlar buna bakar).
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
    /// Sitenin bütün ürünlerini okur. Önceden bilinen ve stoğu (bir varyasyonununki de) ya da fiyatı değişen ürünler döner
    /// (bildirimi kaçan değişiklik); ilk kez okunan ürün yalnız kaydedilir. Tam okumada görülmeyen ürün siteden kalkmış sayılır.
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
            changes.AddRange((await SaveAsync(channel, products, siteUri, cancellationToken)).Where(c => c.HasChanged));
            page++;
        }
        while (hasNext && page <= MaxPages);

        // Sınıra takılan okuma yarımdır; görülmeyen ürün silinmiş sayılmaz.
        var (removedIds, removedVariantIds) = hasNext
            ? (new List<Guid>(), new List<Guid>())
            : await productRepository.MarkMissingAsRemovedAsync(channel.CompanyExtensionId, seenIds, cancellationToken);
        return new SmartAlertProductSyncResult(seenIds.Count, changes, removedIds, removedVariantIds);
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

    /// <summary>
    /// Sipariş satırlarındaki numaraların gösterdiği, kaydı olan ürünler (satırın numarası sitede ürünün ya da varyantın numarasıdır,
    /// <see cref="SmartAlertChannelTraits.LineIdIsVariant"/>); henüz okunmamış ürün gelmez.
    /// </summary>
    internal async Task<Dictionary<string, SmartAlertLineProduct>> ResolveLinesAsync(
        SmartAlertChannel channel, IReadOnlyCollection<string> lineIds, CancellationToken cancellationToken)
    {
        if (lineIds.Count == 0)
            return new Dictionary<string, SmartAlertLineProduct>(StringComparer.OrdinalIgnoreCase);

        if (SmartAlertChannels.Get(channel.ProviderCode).LineIdIsVariant)
        {
            return (await productRepository.GetByExternalVariantIdsAsync(channel.CompanyExtensionId, lineIds, cancellationToken))
                .ToDictionary(
                    v => v.Key,
                    v => new SmartAlertLineProduct(v.Value.ProductId, v.Value.ExternalProductId, v.Value.VariantId),
                    StringComparer.OrdinalIgnoreCase);
        }

        return (await productRepository.GetForUpdateAsync(channel.CompanyExtensionId, lineIds, cancellationToken))
            .ToDictionary(p => p.Key, p => new SmartAlertLineProduct(p.Value.Id, p.Value.ExternalProductId, null), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Satırın ürünü siteden nasıl yeniden okunur: kaydı varsa ürün numarasıyla; yoksa satırın numarasıyla (ürünün ya da varyantın).
    /// </summary>
    internal static StorefrontProductLookup LineLookup(SmartAlertChannel channel, string lineId, SmartAlertLineProduct? known)
        => known is not null
            ? new StorefrontProductLookup(StorefrontProductLookupKind.ProductId, known.ExternalProductId)
            : new StorefrontProductLookup(
                SmartAlertChannels.Get(channel.ProviderCode).LineIdIsVariant ? StorefrontProductLookupKind.VariantId : StorefrontProductLookupKind.ProductId,
                lineId);

    /// <summary>
    /// Siparişin iptal edilmemiş satırlarının ürünü ve varyasyonu. Varyasyon satırın numarasından (varyantı gösteren site) ya da stok
    /// kodu / barkoddan bulunur; bulunamazsa null.
    /// </summary>
    internal async Task<List<(Guid ProductId, Guid? VariantId)>> GetLineItemsAsync(
        IEnumerable<SmartAlertOrderLine> lines, IReadOnlyDictionary<string, SmartAlertLineProduct> known, CancellationToken cancellationToken)
    {
        var items = lines.Where(l => l.ProductId is not null && l.Quantity > l.CancelledQuantity).ToList();
        if (items.Count == 0)
            return [];

        var variants = (await productRepository.GetVariantsOfAsync(items.Select(l => l.ProductId!.Value).Distinct().ToList(), cancellationToken))
            .ToLookup(v => v.ProductId);
        return items
            .Select(l => (l.ProductId!.Value,
                (l.ExternalProductId is { } id && known.TryGetValue(id, out var line) ? line.VariantId : null)
                ?? variants[l.ProductId!.Value].FirstOrDefault(v => IsSameCode(v.StockCode, l.StockCode) || IsSameCode(v.Barcode, l.Barcode))?.Id))
            .ToList();
    }

    /// <summary>Sitenin ürünleri var ama varyasyonları hiç okunmamış mı (varyasyonlar eklenmeden önce okunan site).</summary>
    internal Task<bool> NeedsVariantReadAsync(Guid companyExtensionId, CancellationToken cancellationToken)
        => productRepository.HasProductsWithoutVariantsAsync(companyExtensionId, cancellationToken);

    private static bool IsSameCode(string? left, string? right)
        => !string.IsNullOrWhiteSpace(left) && string.Equals(left.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);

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
        var savedVariants = await productRepository.GetVariantsForUpdateAsync(existing.Values.Select(p => p.Id).ToList(), cancellationToken);
        var added = new List<SmartAlertProduct>();
        var addedVariants = new List<SmartAlertProductVariant>();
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
            var stock = SmartAlertVariantState.Apply(product, before, savedVariants[product.Id].ToList(), item, now, addedVariants);
            changes.Add(new SmartAlertProductChange(before, product, stock));
        }

        await productRepository.SaveAsync(added, addedVariants, cancellationToken);
        return changes;
    }

    /// <summary>Ürün adresleri göreli gelen sitenin adresi; site bildirmiyorsa null (uyarıda bağlantı gösterilmez).</summary>
    private async Task<Uri?> GetSiteUriAsync(SmartAlertChannel channel, CancellationToken cancellationToken)
    {
        var traits = SmartAlertChannels.Get(channel.ProviderCode);
        if (traits.SiteUrlSettingKey is not { } key)
            return null;

        var credentials = await credentialProvider.GetCredentialsAsync(channel.CompanyId, channel.ProviderCode, cancellationToken);
        var text = credentials.Get(key)?.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(text))
            return null;
        if (traits.BareSiteDomain is { } domain && !text.Contains('.', StringComparison.Ordinal))
            text = $"{text}.{domain}";

        return Uri.TryCreate(text.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? text : $"https://{text}", UriKind.Absolute, out var uri)
            ? uri
            : null;
    }
}

/// <summary>Sipariş satırının kaydı olan ürünü.</summary>
/// <param name="ExternalProductId">Ürünün sitedeki numarası.</param>
/// <param name="VariantId">Satır varyantı gösteriyorsa (Shopify) varyasyonun kaydı; satır ürünü gösteriyorsa null.</param>
internal sealed record SmartAlertLineProduct(Guid ProductId, string ExternalProductId, Guid? VariantId);

/// <summary>Tam okumanın sonucu.</summary>
/// <param name="Count">Okunan ürün.</param>
/// <param name="Changes">Önceden bilinen ve stoğu ya da fiyatı değişen ürünler.</param>
/// <param name="RemovedIds">Siteden kalktığı anlaşılan ürünler.</param>
/// <param name="RemovedVariantIds">Siteden kalkan ürünlerin varyasyonları.</param>
internal sealed record SmartAlertProductSyncResult(int Count, List<SmartAlertProductChange> Changes, List<Guid> RemovedIds, List<Guid> RemovedVariantIds);
