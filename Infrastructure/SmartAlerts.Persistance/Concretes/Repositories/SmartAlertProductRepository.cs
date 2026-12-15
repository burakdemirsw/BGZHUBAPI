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
    public async Task SaveAsync(IReadOnlyCollection<SmartAlertProduct> newProducts, CancellationToken cancellationToken = default)
    {
        context.AddRange(newProducts);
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
    public async Task<List<Guid>> MarkMissingAsRemovedAsync(
        Guid companyExtensionId, IReadOnlySet<string> seenExternalIds, CancellationToken cancellationToken = default)
    {
        var current = await context.Set<SmartAlertProduct>().AsNoTracking()
            .Where(p => p.CompanyExtensionId == companyExtensionId && !p.IsRemoved)
            .Select(p => new { p.Id, p.ExternalProductId })
            .ToListAsync(cancellationToken);

        var removed = current.Where(p => !seenExternalIds.Contains(p.ExternalProductId)).Select(p => p.Id).ToList();
        var now = DateTime.UtcNow;
        foreach (var ids in removed.Chunk(SmartAlertBatch.Size))
        {
            await context.Set<SmartAlertProduct>()
                .Where(p => ids.Contains(p.Id))
                .ExecuteUpdateAsync(u => u
                    .SetProperty(p => p.IsRemoved, true)
                    .SetProperty(p => p.IsActive, false)
                    .SetProperty(p => p.UpdatedDate, now), cancellationToken);
        }

        return removed;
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
    public Task<Dictionary<Guid, int>> CountBySiteAsync(Guid companyId, CancellationToken cancellationToken = default)
        => context.Set<SmartAlertProduct>().AsNoTracking()
            .Where(p => p.CompanyId == companyId && !p.IsRemoved)
            .GroupBy(p => p.CompanyExtensionId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    private static IQueryable<SmartAlertProductSummary> Summaries(IQueryable<SmartAlertProduct> products)
        => products.Select(p => new SmartAlertProductSummary(p.Id, p.CompanyExtensionId, p.Name, p.StockCode, p.StockQuantity, p.IsActive, p.IsRemoved));
}

/// <summary>Toplu güncellemelerin tek seferdeki satır sayısı.</summary>
internal static class SmartAlertBatch
{
    public const int Size = 1000;
}
