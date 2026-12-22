using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Context;

namespace Storefront.Persistance.Concretes.Repositories;

/// <inheritdoc />
public class StorefrontCatalogImageRepository(StorefrontDbContext context) : IStorefrontCatalogImageRepository
{
    private DbSet<StorefrontCatalogImage> Images => context.Set<StorefrontCatalogImage>();

    /// <summary>
    /// Görselleri taranan (satışta ve stokta; firma açtıysa stoksuzlar da) ürünler: <see cref="StorefrontImageRules.IsScannedProduct"/>.
    /// </summary>
    private IQueryable<StorefrontCatalogProduct> ScannedProducts
        => context.Set<StorefrontCatalogProduct>().Where(IsScannedProduct);

    private Expression<Func<StorefrontCatalogProduct, bool>> IsScannedProduct
        => StorefrontImageRules.IsScannedProduct(context.Set<StorefrontWidget>());

    /// <summary>
    /// Görselleri taranan ürünlerin kaldırılmamış görselleri. Stokta olmayan ürünün görsel listesi de tutulur (stoğa girince
    /// hemen taranır, benzeri aranırken ana görseli okunur) ama taranmaz ve sayılmaz.
    /// </summary>
    private IQueryable<StorefrontCatalogImage> ActiveImages =>
        from image in Images
        join product in ScannedProducts
            on new { image.CompanyExtensionId, image.ExternalProductId } equals new { product.CompanyExtensionId, product.ExternalProductId }
        where image.StatusCode != StorefrontCodes.ImageStatuses.Removed
        select image;

    /// <inheritdoc />
    public async Task SyncAsync(Guid companyId, Guid companyExtensionId, IReadOnlyList<StorefrontProductImages> products, CancellationToken cancellationToken = default)
    {
        if (products.Count == 0)
            return;

        var productIds = products.Select(p => p.ExternalProductId).Distinct().ToList();
        var existing = (await Images
                .Where(i => i.CompanyExtensionId == companyExtensionId && productIds.Contains(i.ExternalProductId))
                .ToListAsync(cancellationToken))
            .ToLookup(i => i.ExternalProductId);

        var now = DateTime.UtcNow;
        foreach (var product in products.DistinctBy(p => p.ExternalProductId))
        {
            var current = existing[product.ExternalProductId].ToDictionary(i => i.ImageUrl, StringComparer.OrdinalIgnoreCase);
            for (var order = 0; order < product.Images.Count; order++)
            {
                var source = product.Images[order];
                if (!current.Remove(source.Url, out var image))
                {
                    Images.Add(new StorefrontCatalogImage
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = companyId,
                        CompanyExtensionId = companyExtensionId,
                        ExternalProductId = product.ExternalProductId,
                        ImageUrl = source.Url,
                        SmallImageUrl = source.SmallUrl,
                        SortOrder = order,
                        StatusCode = StorefrontCodes.ImageStatuses.Pending,
                        CreatedDate = now,
                        UpdatedDate = now,
                    });
                    continue;
                }

                if (image.StatusCode == StorefrontCodes.ImageStatuses.Removed)
                {
                    image.StatusCode = StorefrontCodes.ImageStatuses.Pending;
                    image.AttemptCount = 0;
                    image.UpdatedDate = now;
                }
                if (image.SortOrder != order || image.SmallImageUrl != source.SmallUrl)
                {
                    image.SortOrder = order;
                    image.SmallImageUrl = source.SmallUrl;
                    image.UpdatedDate = now;
                }
            }

            // Listede kalmayan görsel üründen kaldırılmıştır.
            foreach (var image in current.Values.Where(i => i.StatusCode != StorefrontCodes.ImageStatuses.Removed))
            {
                image.StatusCode = StorefrontCodes.ImageStatuses.Removed;
                image.UpdatedDate = now;
            }
        }

        await SaveAsync(null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<List<Guid>> GetExtensionsAsync(IReadOnlySet<Guid> excludedCompanyIds, CancellationToken cancellationToken = default)
        => Images.Where(i => !excludedCompanyIds.Contains(i.CompanyId)).Select(i => i.CompanyExtensionId).Distinct().ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<StorefrontImageChangeMarker> GetChangeMarkerAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        // IX_StorefrontCatalogProducts_Updated (CompanyExtensionId, UpdatedDate) ile okunur; ürün satırlarına gidilmez.
        var products = context.Set<StorefrontCatalogProduct>().Where(p => p.CompanyExtensionId == companyExtensionId);
        var productsUpdatedDate = await products.MaxAsync(p => (DateTime?)p.UpdatedDate, cancellationToken);
        var productCount = await products.CountAsync(cancellationToken);
        var widgetUpdatedDate = await context.Set<StorefrontWidget>()
            .Where(w => w.CompanyExtensionId == companyExtensionId)
            .MaxAsync(w => (DateTime?)w.UpdatedDate, cancellationToken);
        return new StorefrontImageChangeMarker(productsUpdatedDate, productCount, widgetUpdatedDate);
    }

    /// <inheritdoc />
    public Task<int> ResetIndexedAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return Images
            .Where(i => i.CompanyExtensionId == companyExtensionId && i.StatusCode == StorefrontCodes.ImageStatuses.Indexed)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(i => i.StatusCode, StorefrontCodes.ImageStatuses.Pending)
                    .SetProperty(i => i.IndexedDate, (DateTime?)null)
                    .SetProperty(i => i.UpdatedDate, now),
                cancellationToken);
    }

    /// <inheritdoc />
    public Task<List<StorefrontCatalogImage>> GetPendingAsync(Guid companyExtensionId, string modelVersion, int limit, CancellationToken cancellationToken = default)
        => WherePending(ActiveImages.Where(i => i.CompanyExtensionId == companyExtensionId), modelVersion)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<List<StorefrontCatalogImage>> GetObsoleteAsync(Guid companyExtensionId, int limit, CancellationToken cancellationToken = default)
        => WhereObsolete(Images.Where(i => i.CompanyExtensionId == companyExtensionId))
            .OrderBy(i => i.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task SaveAsync(IReadOnlyCollection<StorefrontCatalogImage>? remove = null, CancellationToken cancellationToken = default)
    {
        if (remove is { Count: > 0 })
            Images.RemoveRange(remove);

        await context.SaveChangesAsync(cancellationToken);
        context.ChangeTracker.Clear();
    }

    /// <inheritdoc />
    public Task<Guid?> FindIndexedImageAsync(Guid companyExtensionId, string externalProductId, string modelVersion, CancellationToken cancellationToken = default)
        => Images
            .Where(i => i.CompanyExtensionId == companyExtensionId && i.ExternalProductId == externalProductId
                && i.StatusCode == StorefrontCodes.ImageStatuses.Indexed && i.ModelVersion == modelVersion)
            .OrderBy(i => i.SortOrder)
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public Task<StorefrontCatalogImage?> FindMainImageAsync(Guid companyExtensionId, string externalProductId, CancellationToken cancellationToken = default)
        => Images
            .AsNoTracking()
            .Where(i => i.CompanyExtensionId == companyExtensionId && i.ExternalProductId == externalProductId
                && i.StatusCode != StorefrontCodes.ImageStatuses.Removed)
            .OrderBy(i => i.SortOrder)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<StorefrontImageIndexStatusResponse> GetStatusAsync(Guid companyExtensionId, string modelVersion, bool isEnabled, CancellationToken cancellationToken = default)
    {
        var images = ActiveImages.Where(i => i.CompanyExtensionId == companyExtensionId);
        var indexed = images.Where(i => i.StatusCode == StorefrontCodes.ImageStatuses.Indexed && i.ModelVersion == modelVersion);

        var total = await images.CountAsync(cancellationToken);
        var indexedCount = await indexed.CountAsync(cancellationToken);
        var failedCount = await images.CountAsync(
            i => i.StatusCode == StorefrontCodes.ImageStatuses.Failed && i.AttemptCount >= StorefrontImageRules.MaxAttempts, cancellationToken);
        var lastIndexedDate = await indexed.MaxAsync(i => i.IndexedDate, cancellationToken);

        return new StorefrontImageIndexStatusResponse(isEnabled, total, indexedCount, total - indexedCount - failedCount, failedCount, lastIndexedDate);
    }

    /// <inheritdoc />
    public IQueryable<StorefrontCatalogProduct> WhereImageState(IQueryable<StorefrontCatalogProduct> products, string state, string modelVersion)
    {
        // Durum sayımıyla (GetStatusAsync) aynı ayrım: taranan, defalarca açılamayan, kalanı sırada.
        var images = Images.Where(i => i.StatusCode != StorefrontCodes.ImageStatuses.Removed);
        var indexed = images.Where(IsIndexed(modelVersion));
        var failed = images.Where(IsFailed);
        var pending = images.Where(IsWaiting(modelVersion));
        // Görselleri taranmayan (stokta olmayan) ürün hiçbir duruma girmez.
        var active = products.Where(IsScannedProduct);

        return state switch
        {
            StorefrontProductImageStates.Indexed => active.Where(p =>
                indexed.Any(i => i.CompanyExtensionId == p.CompanyExtensionId && i.ExternalProductId == p.ExternalProductId)),
            StorefrontProductImageStates.Pending => active.Where(p =>
                !indexed.Any(i => i.CompanyExtensionId == p.CompanyExtensionId && i.ExternalProductId == p.ExternalProductId)
                && pending.Any(i => i.CompanyExtensionId == p.CompanyExtensionId && i.ExternalProductId == p.ExternalProductId)),
            StorefrontProductImageStates.Failed => active.Where(p =>
                !indexed.Any(i => i.CompanyExtensionId == p.CompanyExtensionId && i.ExternalProductId == p.ExternalProductId)
                && !pending.Any(i => i.CompanyExtensionId == p.CompanyExtensionId && i.ExternalProductId == p.ExternalProductId)
                && failed.Any(i => i.CompanyExtensionId == p.CompanyExtensionId && i.ExternalProductId == p.ExternalProductId)),
            StorefrontProductImageStates.None => active.Where(p =>
                !images.Any(i => i.CompanyExtensionId == p.CompanyExtensionId && i.ExternalProductId == p.ExternalProductId)),
            _ => products,
        };
    }

    /// <inheritdoc />
    public async Task<Dictionary<string, StorefrontProductImageScanResponse>> GetProductScansAsync(
        Guid companyExtensionId, IReadOnlyCollection<string> externalProductIds, string modelVersion, CancellationToken cancellationToken = default)
    {
        var scans = new Dictionary<string, StorefrontProductImageScanResponse>(StringComparer.OrdinalIgnoreCase);
        var ids = externalProductIds.Distinct().ToList();
        if (ids.Count == 0)
            return scans;

        // Stokta olmayan ürünün görselleri taranmaz: sözlükte yer almaz.
        var scanned = await ScannedProducts
            .Where(p => p.CompanyExtensionId == companyExtensionId && ids.Contains(p.ExternalProductId))
            .Select(p => p.ExternalProductId)
            .Distinct()
            .ToListAsync(cancellationToken);
        if (scanned.Count == 0)
            return scans;

        var rows = await Images
            .Where(i => i.CompanyExtensionId == companyExtensionId && scanned.Contains(i.ExternalProductId)
                && i.StatusCode != StorefrontCodes.ImageStatuses.Removed)
            .GroupBy(i => i.ExternalProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Total = g.Count(),
                Indexed = g.Count(i => i.StatusCode == StorefrontCodes.ImageStatuses.Indexed && i.ModelVersion == modelVersion),
                Failed = g.Count(i => i.StatusCode == StorefrontCodes.ImageStatuses.Failed && i.AttemptCount >= StorefrontImageRules.MaxAttempts),
            })
            .ToListAsync(cancellationToken);

        foreach (var r in rows)
        {
            scans[r.ProductId] = new StorefrontProductImageScanResponse(
                r.Indexed > 0 ? StorefrontProductImageStates.Indexed
                    : r.Total > r.Failed ? StorefrontProductImageStates.Pending
                    : StorefrontProductImageStates.Failed,
                r.Total,
                r.Indexed);
        }
        foreach (var productId in scanned.Where(id => !scans.ContainsKey(id)))
            scans[productId] = new StorefrontProductImageScanResponse(StorefrontProductImageStates.None, 0, 0);
        return scans;
    }

    private static Expression<Func<StorefrontCatalogImage, bool>> IsIndexed(string modelVersion)
        => i => i.StatusCode == StorefrontCodes.ImageStatuses.Indexed && i.ModelVersion == modelVersion;

    /// <summary>Defalarca denenip bırakılan görsel.</summary>
    private static readonly Expression<Func<StorefrontCatalogImage, bool>> IsFailed
        = i => i.StatusCode == StorefrontCodes.ImageStatuses.Failed && i.AttemptCount >= StorefrontImageRules.MaxAttempts;

    /// <summary>Taranmayı (ya da yeniden denenmeyi) bekleyen görsel; kaldırılanlar çağıranda ayrılır.</summary>
    private static Expression<Func<StorefrontCatalogImage, bool>> IsWaiting(string modelVersion)
        => i => i.StatusCode == StorefrontCodes.ImageStatuses.Pending
            || (i.StatusCode == StorefrontCodes.ImageStatuses.Indexed && i.ModelVersion != modelVersion)
            || (i.StatusCode == StorefrontCodes.ImageStatuses.Failed && i.AttemptCount < StorefrontImageRules.MaxAttempts);

    /// <summary>Hiç taranmamış, başka modelle taranmış ya da yeniden deneme zamanı gelmiş görseller.</summary>
    private static IQueryable<StorefrontCatalogImage> WherePending(IQueryable<StorefrontCatalogImage> images, string modelVersion)
    {
        var now = DateTime.UtcNow;
        return images.Where(i =>
            i.StatusCode == StorefrontCodes.ImageStatuses.Pending
            || (i.StatusCode == StorefrontCodes.ImageStatuses.Indexed && i.ModelVersion != modelVersion)
            || (i.StatusCode == StorefrontCodes.ImageStatuses.Failed
                && i.AttemptCount < StorefrontImageRules.MaxAttempts
                && i.NextAttemptDate <= now));
    }

    /// <summary>
    /// Üründen kaldırılan görseller ve görselleri artık taranmayan (satıştan kalkan, stoğu biten ya da dizinden silinen)
    /// ürünlerin taranmış görselleri.
    /// </summary>
    private IQueryable<StorefrontCatalogImage> WhereObsolete(IQueryable<StorefrontCatalogImage> images)
        => images.Where(i =>
            i.StatusCode == StorefrontCodes.ImageStatuses.Removed
            || (i.StatusCode == StorefrontCodes.ImageStatuses.Indexed
                && !ScannedProducts.Any(p => p.CompanyExtensionId == i.CompanyExtensionId && p.ExternalProductId == i.ExternalProductId)));
}
