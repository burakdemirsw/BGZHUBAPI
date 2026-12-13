using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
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
    public async Task<StorefrontProductRefreshResult> RefreshProductAsync(StorefrontProductNotice notice, CancellationToken cancellationToken = default)
    {
        var (target, lookup) = notice;
        // Abonelik yenilenince gece taraması arada değişen ürünleri yazar.
        if (await serviceGate.IsStoppedAsync(target.CompanyId, AppCodes.StorefrontAssistant, cancellationToken))
            return new StorefrontProductRefreshResult(true);

        var provider = providers.FirstOrDefault(p => string.Equals(p.ProviderCode, target.ProviderCode, StringComparison.OrdinalIgnoreCase))
            ?? throw StorefrontErrors.CatalogProviderNotSupported(target.ProviderCode);

        var product = await provider.FindProductAsync(target.CompanyId, lookup, cancellationToken);
        if (product is null)
        {
            // Dizindeki ürün siteden kaldırılmıştır. Dizinde de yoksa yeni eklenmiş olabilir: yeniden denenir. Stok kodu /
            // barkodla bulunamayan ürünün hangisi olduğu bilinmez; o da yeniden denenir, olmazsa gece taraması düzeltir.
            return new StorefrontProductRefreshResult(
                lookup.Kind == StorefrontProductLookupKind.ProductId
                && await catalogRepository.DeactivateAsync(target.CompanyExtensionId, lookup.Value, cancellationToken) > 0);
        }

        await catalogRepository.UpsertAsync(
            target.CompanyExtensionId, [StorefrontCatalogRows.ToRow(target, product, DateTime.UtcNow)], cancellationToken);
        // Ürün kaydedildikten sonra: görsel taraması yalnız dizindeki ürünlere bakar.
        await imageIndexService.QueueAsync(target, [product], cancellationToken);
        return new StorefrontProductRefreshResult(true, product.ExternalProductId);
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
