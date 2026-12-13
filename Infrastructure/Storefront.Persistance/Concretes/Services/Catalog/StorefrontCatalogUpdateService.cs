using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <inheritdoc />
public class StorefrontCatalogUpdateService(
    IEnumerable<IStorefrontProductLookupProvider> providers,
    IStorefrontCatalogRepository catalogRepository,
    IStorefrontRepository<StorefrontCatalogSyncState> stateRepository,
    IStorefrontImageIndexService imageIndexService,
    ISubscriptionServiceGate serviceGate) : IStorefrontCatalogUpdateService
{
    /// <inheritdoc />
    public async Task RefreshProductAsync(StorefrontProductNotice notice, CancellationToken cancellationToken = default)
    {
        var (target, lookup) = notice;
        // Abonelik yenilenince gece taraması arada değişen ürünleri yazar.
        if (await serviceGate.IsStoppedAsync(target.CompanyId, cancellationToken))
            return;

        var provider = providers.FirstOrDefault(p => string.Equals(p.ProviderCode, target.ProviderCode, StringComparison.OrdinalIgnoreCase))
            ?? throw StorefrontErrors.CatalogProviderNotSupported(target.ProviderCode);

        var product = await provider.FindProductAsync(target.CompanyId, lookup, cancellationToken);
        if (product is null)
        {
            // Stok kodu / barkodla bulunamayan ürünün hangisi olduğu bilinmez; gece taraması düzeltir.
            if (lookup.Kind == StorefrontProductLookupKind.ProductId)
                await catalogRepository.DeactivateAsync(target.CompanyExtensionId, lookup.Value, cancellationToken);
            return;
        }

        await catalogRepository.UpsertAsync(
            target.CompanyExtensionId, [StorefrontCatalogRows.ToRow(target, product, DateTime.UtcNow)], cancellationToken);
        // Ürün kaydedildikten sonra: görsel taraması yalnız dizindeki ürünlere bakar.
        await imageIndexService.QueueAsync(target, [product], cancellationToken);
    }

    /// <inheritdoc />
    public async Task RequestFullScanAsync(StorefrontCatalogTarget target, CancellationToken cancellationToken = default)
    {
        var state = await stateRepository
            .GetWhere(s => s.CompanyExtensionId == target.CompanyExtensionId)
            .FirstOrDefaultAsync(cancellationToken);
        // Kaydı olmayan eklenti hiç taranmamıştır, zaten sıradadır.
        if (state is null)
            return;

        state.LastRunDate = null;
        state.UpdatedDate = DateTime.UtcNow;
        await stateRepository.SaveChangesAsync();
    }
}
