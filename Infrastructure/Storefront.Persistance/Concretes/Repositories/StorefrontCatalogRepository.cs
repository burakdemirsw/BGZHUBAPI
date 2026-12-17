using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;
using Storefront.Persistance.Context;

namespace Storefront.Persistance.Concretes.Repositories;

/// <inheritdoc />
public class StorefrontCatalogRepository(StorefrontDbContext context) : IStorefrontCatalogRepository
{
    /// <inheritdoc />
    public async Task UpsertAsync(Guid companyExtensionId, IReadOnlyList<StorefrontCatalogProduct> rows, CancellationToken cancellationToken = default)
    {
        if (rows.Count == 0)
            return;

        var products = context.Set<StorefrontCatalogProduct>();
        var externalIds = rows.Select(r => r.ExternalProductId).Distinct().ToList();
        var existing = await products
            .Where(p => p.CompanyExtensionId == companyExtensionId && externalIds.Contains(p.ExternalProductId))
            .ToDictionaryAsync(p => p.ExternalProductId, cancellationToken);

        foreach (var row in rows.DistinctBy(r => r.ExternalProductId))
        {
            if (existing.TryGetValue(row.ExternalProductId, out var current))
            {
                current.Name = row.Name;
                current.Brand = row.Brand;
                current.Category = row.Category;
                current.ProductUrl = row.ProductUrl;
                current.ImageUrl = row.ImageUrl;
                current.MinPrice = row.MinPrice;
                current.CurrencyCode = row.CurrencyCode;
                current.TotalStock = row.TotalStock;
                current.MaxVariantStock = row.MaxVariantStock;
                current.SearchText = row.SearchText;
                current.IsActive = row.IsActive;
                current.LastSyncedDate = row.LastSyncedDate;
                current.UpdatedDate = row.UpdatedDate;
            }
            else
            {
                products.Add(row);
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        // Senkron yüzlerce sayfa yazabilir; izlenen satırlar birikip her kayıtta yavaşlamasın.
        context.ChangeTracker.Clear();
    }

    /// <inheritdoc />
    public Task<int> DeactivateNotSyncedSinceAsync(Guid companyExtensionId, DateTime since, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return context.Set<StorefrontCatalogProduct>()
            .Where(p => p.CompanyExtensionId == companyExtensionId && p.IsActive && p.LastSyncedDate < since)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.IsActive, false)
                .SetProperty(p => p.UpdatedDate, now), cancellationToken);
    }

    /// <inheritdoc />
    public Task<int> DeactivateAsync(Guid companyExtensionId, string externalProductId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return context.Set<StorefrontCatalogProduct>()
            .Where(p => p.CompanyExtensionId == companyExtensionId && p.ExternalProductId == externalProductId && p.IsActive)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.IsActive, false)
                .SetProperty(p => p.UpdatedDate, now), cancellationToken);
    }

    /// <inheritdoc />
    public Task<int> CountActiveAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
        => context.Set<StorefrontCatalogProduct>()
            .CountAsync(p => p.CompanyExtensionId == companyExtensionId && p.IsActive, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontCatalogShowcaseRow>> GetShowcaseAsync(Guid companyExtensionId, int take, CancellationToken cancellationToken = default)
        => await context.Set<StorefrontCatalogProduct>()
            .AsNoTracking()
            .Where(p => p.CompanyExtensionId == companyExtensionId && p.IsActive
                && p.ImageUrl != null && p.ImageUrl != ""
                && (p.MaxVariantStock ?? p.TotalStock) > 0)
            .OrderByDescending(p => p.CreatedDate)
            .Take(take)
            .Select(p => new StorefrontCatalogShowcaseRow(p.Name, p.ImageUrl!))
            .ToListAsync(cancellationToken);
}
