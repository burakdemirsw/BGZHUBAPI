using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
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
    public async Task SavePageAsync(IReadOnlyCollection<SmartAlertProduct> newProducts, CancellationToken cancellationToken = default)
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
    public async Task MarkMissingAsRemovedAsync(
        Guid companyExtensionId, IReadOnlySet<string> seenExternalIds, CancellationToken cancellationToken = default)
    {
        var current = await context.Set<SmartAlertProduct>().AsNoTracking()
            .Where(p => p.CompanyExtensionId == companyExtensionId && !p.IsRemoved)
            .Select(p => new { p.Id, p.ExternalProductId })
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var ids in current.Where(p => !seenExternalIds.Contains(p.ExternalProductId)).Select(p => p.Id).Chunk(SmartAlertBatch.Size))
        {
            await context.Set<SmartAlertProduct>()
                .Where(p => ids.Contains(p.Id))
                .ExecuteUpdateAsync(u => u
                    .SetProperty(p => p.IsRemoved, true)
                    .SetProperty(p => p.IsActive, false)
                    .SetProperty(p => p.UpdatedDate, now), cancellationToken);
        }
    }

    /// <inheritdoc />
    public Task<Dictionary<string, Guid>> GetIdsAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
        => context.Set<SmartAlertProduct>().AsNoTracking()
            .Where(p => p.CompanyExtensionId == companyExtensionId)
            .Select(p => new { p.ExternalProductId, p.Id })
            .ToDictionaryAsync(p => p.ExternalProductId, p => p.Id, StringComparer.OrdinalIgnoreCase, cancellationToken);

    /// <inheritdoc />
    public Task<Dictionary<Guid, SmartAlertProduct>> GetByIdsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
        => context.Set<SmartAlertProduct>().AsNoTracking()
            .Where(p => productIds.Contains(p.Id) && !p.IsRemoved)
            .ToDictionaryAsync(p => p.Id, cancellationToken);

    /// <inheritdoc />
    public Task<List<SmartAlertProduct>> GetCheapenedAsync(Guid companyId, DateTime since, CancellationToken cancellationToken = default)
        => context.Set<SmartAlertProduct>().AsNoTracking()
            .Where(p => p.CompanyId == companyId && p.ReferencePriceDate >= since && p.IsActive && p.Price < p.ReferencePrice)
            .ToListAsync(cancellationToken);
}

/// <summary>Toplu güncellemelerin tek seferdeki satır sayısı.</summary>
internal static class SmartAlertBatch
{
    public const int Size = 1000;
}
