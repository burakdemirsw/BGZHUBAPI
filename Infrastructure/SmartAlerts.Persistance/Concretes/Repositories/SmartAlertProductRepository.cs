using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Context;

namespace SmartAlerts.Persistance.Concretes.Repositories;

/// <inheritdoc />
public class SmartAlertProductRepository(SmartAlertsDbContext context) : ISmartAlertProductRepository
{
    /// <inheritdoc />
    public Task<Dictionary<string, SmartAlertProduct>> GetForUpdateAsync(
        Guid companyExtensionId, IReadOnlyCollection<string> externalProductIds, CancellationToken cancellationToken = default)
        => context.Set<SmartAlertProduct>()
            .Where(p => p.CompanyExtensionId == companyExtensionId && externalProductIds.Contains(p.ExternalProductId))
            .ToDictionaryAsync(p => p.ExternalProductId, StringComparer.OrdinalIgnoreCase, cancellationToken);

    /// <inheritdoc />
    public async Task<Dictionary<string, SmartAlertVariantRef>> GetByExternalVariantIdsAsync(
        Guid companyExtensionId, IReadOnlyCollection<string> externalVariantIds, CancellationToken cancellationToken = default)
    {
        var refs = await (
                from variant in context.Set<SmartAlertProductVariant>().AsNoTracking()
                join product in context.Set<SmartAlertProduct>().AsNoTracking() on variant.ProductId equals product.Id
                where product.CompanyExtensionId == companyExtensionId && externalVariantIds.Contains(variant.ExternalVariantId)
                select new { variant.ExternalVariantId, Ref = new SmartAlertVariantRef(variant.Id, product.Id, product.ExternalProductId) })
            .ToListAsync(cancellationToken);

        // Aynı numara iki üründe olamaz (sitede tekil); olursa ilki alınır.
        return refs
            .GroupBy(r => r.ExternalVariantId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Ref, StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public async Task<ILookup<Guid, SmartAlertProductVariant>> GetVariantsForUpdateAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
    {
        var variants = new List<SmartAlertProductVariant>();
        foreach (var ids in productIds.Chunk(SmartAlertBatch.Size))
            variants.AddRange(await context.Set<SmartAlertProductVariant>().Where(v => ids.Contains(v.ProductId)).ToListAsync(cancellationToken));
        return variants.ToLookup(v => v.ProductId);
    }

    /// <inheritdoc />
    public async Task SaveAsync(
        IReadOnlyCollection<SmartAlertProduct> newProducts, IReadOnlyCollection<SmartAlertProductVariant> newVariants, CancellationToken cancellationToken = default)
    {
        context.AddRange(newProducts);
        context.AddRange(newVariants);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            // Yazılamayan sayfa bağlamda kalıp okuma durumunun yazılmasını bozmasın.
            context.ChangeTracker.Clear();
        }
    }

    /// <inheritdoc />
    public async Task<(List<Guid> ProductIds, List<Guid> VariantIds)> MarkMissingAsRemovedAsync(
        Guid companyExtensionId, IReadOnlySet<string> seenExternalIds, CancellationToken cancellationToken = default)
    {
        var current = await context.Set<SmartAlertProduct>().AsNoTracking()
            .Where(p => p.CompanyExtensionId == companyExtensionId && !p.IsRemoved)
            .Select(p => new { p.Id, p.ExternalProductId })
            .ToListAsync(cancellationToken);

        var removed = current.Where(p => !seenExternalIds.Contains(p.ExternalProductId)).Select(p => p.Id).ToList();
        var removedVariants = new List<Guid>();
        var now = DateTime.UtcNow;
        foreach (var ids in removed.Chunk(SmartAlertBatch.Size))
        {
            await context.Set<SmartAlertProduct>()
                .Where(p => ids.Contains(p.Id))
                .ExecuteUpdateAsync(u => u
                    .SetProperty(p => p.IsRemoved, true)
                    .SetProperty(p => p.IsActive, false)
                    .SetProperty(p => p.UpdatedDate, now), cancellationToken);

            var variants = context.Set<SmartAlertProductVariant>().Where(v => ids.Contains(v.ProductId) && !v.IsRemoved);
            removedVariants.AddRange(await variants.Select(v => v.Id).ToListAsync(cancellationToken));
            await variants.ExecuteUpdateAsync(u => u
                .SetProperty(v => v.IsRemoved, true)
                .SetProperty(v => v.IsActive, false)
                .SetProperty(v => v.UpdatedDate, now), cancellationToken);
        }

        return (removed, removedVariants);
    }

    /// <inheritdoc />
    public async Task<(List<SmartAlertProductSummary> Items, int TotalCount)> GetPagedAsync(
        IReadOnlyCollection<Guid> companyExtensionIds, IReadOnlyCollection<string> words, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.Set<SmartAlertProduct>().AsNoTracking()
            .Where(p => companyExtensionIds.Contains(p.CompanyExtensionId) && !p.IsRemoved);
        foreach (var word in words)
            query = query.Where(p => p.Name.Contains(word) || p.SearchCodes!.Contains(word));

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await Summaries(query.OrderByDescending(p => p.IsActive).ThenBy(p => p.Name).ThenBy(p => p.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize))
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    /// <inheritdoc />
    public Task<List<SmartAlertProductSummary>> GetSummariesAsync(
        Guid companyId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
        => Summaries(context.Set<SmartAlertProduct>().AsNoTracking()
                .Where(p => p.CompanyId == companyId && productIds.Contains(p.Id))
                .OrderBy(p => p.Name).ThenBy(p => p.Id))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<List<SmartAlertProductVariantSummary>> GetVariantSummariesAsync(
        Guid companyId, IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken = default)
    {
        var result = new List<SmartAlertProductVariantSummary>();
        foreach (var ids in variantIds.Chunk(SmartAlertBatch.Size))
        {
            result.AddRange(await VariantSummaries(context.Set<SmartAlertProductVariant>().AsNoTracking()
                    .Where(v => v.CompanyId == companyId && ids.Contains(v.Id)))
                .ToListAsync(cancellationToken));
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<List<SmartAlertProductVariantSummary>> GetVariantsOfAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
    {
        var result = new List<SmartAlertProductVariantSummary>();
        foreach (var ids in productIds.Chunk(SmartAlertBatch.Size))
        {
            result.AddRange(await VariantSummaries(context.Set<SmartAlertProductVariant>().AsNoTracking()
                    .Where(v => ids.Contains(v.ProductId) && !v.IsRemoved)
                    .OrderBy(v => v.ProductId).ThenBy(v => v.SortOrder))
                .ToListAsync(cancellationToken));
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<bool> HasProductsWithoutVariantsAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var products = context.Set<SmartAlertProduct>().AsNoTracking().Where(p => p.CompanyExtensionId == companyExtensionId);
        if (!await products.AnyAsync(p => !p.IsRemoved, cancellationToken))
            return false;

        return !await (
                from variant in context.Set<SmartAlertProductVariant>().AsNoTracking()
                join product in products on variant.ProductId equals product.Id
                select variant.Id)
            .AnyAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task<Dictionary<Guid, int>> CountBySiteAsync(Guid companyId, CancellationToken cancellationToken = default)
        => context.Set<SmartAlertProduct>().AsNoTracking()
            .Where(p => p.CompanyId == companyId && !p.IsRemoved)
            .GroupBy(p => p.CompanyExtensionId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    private static IQueryable<SmartAlertProductSummary> Summaries(IQueryable<SmartAlertProduct> products)
        => products.Select(p => new SmartAlertProductSummary(p.Id, p.CompanyExtensionId, p.Name, p.StockCode, p.StockQuantity, p.IsActive, p.IsRemoved));

    private static IQueryable<SmartAlertProductVariantSummary> VariantSummaries(IQueryable<SmartAlertProductVariant> variants)
        => variants.Select(v => new SmartAlertProductVariantSummary(
            v.Id, v.ProductId, v.Label, v.StockCode, v.Barcode, v.StockQuantity, v.IsActive, v.IsRemoved, v.SortOrder));
}

/// <summary>Toplu güncellemelerin tek seferdeki satır sayısı.</summary>
internal static class SmartAlertBatch
{
    public const int Size = 1000;
}
