#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;

namespace OrderTracking.Persistance.Concretes.Services
{
    /// <summary>
    /// <see cref="IOrderTrackingOrderReader"/> implementasyonu: extension'ın kodundan sağlayıcıyı
    /// (<see cref="IOrderTrackingOrderProvider"/>) seçer. Sağlayıcılar DI'dan toplanır; yeni sağlayıcı bu
    /// sınıfı değiştirmeden eklenir.
    /// </summary>
    public sealed class OrderTrackingOrderReader : IOrderTrackingOrderReader
    {
        /// <summary>Sitedeki sipariş sayısının saklanma süresi; Ticimax'te sayım bütün siparişleri sayfa sayfa okur.</summary>
        private static readonly TimeSpan OrderCountCacheDuration = TimeSpan.FromMinutes(30);

        /// <summary>
        /// Bir sitenin siparişleri aynı anda bir kez sayılır: dönem art arda değişince sayımlar üst üste binip sitenin istek
        /// sınırına (Ticimax 429) takılıyordu. Sıra bekleyen istek, önceki sayım aynı dönemi saymışsa onu kullanır.
        /// </summary>
        private static readonly ConcurrentDictionary<(Guid CompanyId, Guid ExtensionId), SemaphoreSlim> CountGates = new();

        private readonly IExtensionDefinitionRepository _extensionDefinitionRepository;
        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly IMemoryCache _cache;
        private readonly IReadOnlyDictionary<string, IOrderTrackingOrderProvider> _providers;

        public OrderTrackingOrderReader(
            IExtensionDefinitionRepository extensionDefinitionRepository,
            ICompanyExtensionRepository companyExtensionRepository,
            IMemoryCache cache,
            IEnumerable<IOrderTrackingOrderProvider> providers)
        {
            _cache = cache;
            _extensionDefinitionRepository = extensionDefinitionRepository;
            _companyExtensionRepository = companyExtensionRepository;
            _providers = providers.ToDictionary(
                p => OrderTrackingProviderCodes.Normalize(p.ProviderCode),
                StringComparer.Ordinal);
        }

        /// <inheritdoc />
        public async Task<OrderTrackingProviderOrder> ReadAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var normalizedOrderNumber = orderNumber?.Trim();
            if (string.IsNullOrWhiteSpace(normalizedOrderNumber))
                throw AppErrors.OrderTrackingOrderNumberRequired;

            var provider = await ResolveProviderAsync(companyId, extensionId, cancellationToken);

            return await provider.GetOrderAsync(companyId, normalizedOrderNumber, cancellationToken)
                ?? throw AppErrors.OrderTrackingOrderNotFound;
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<OrderTrackingProviderOrder>> ReadByCustomerAsync(
            Guid companyId,
            Guid extensionId,
            string externalCustomerId,
            int limit,
            CancellationToken cancellationToken = default)
        {
            var provider = await ResolveProviderAsync(companyId, extensionId, cancellationToken);
            return await provider.GetOrdersByCustomerAsync(companyId, externalCustomerId, limit, cancellationToken) ?? [];
        }

        /// <inheritdoc />
        public async Task<int?> CountAsync(
            Guid companyId,
            Guid extensionId,
            DateTime startUtc,
            DateTime endUtc,
            CancellationToken cancellationToken = default)
        {
            var provider = await ResolveProviderAsync(companyId, extensionId, cancellationToken);

            var cacheKey = (nameof(OrderTrackingOrderReader), companyId, extensionId, startUtc, endUtc);
            if (_cache.TryGetValue(cacheKey, out int? cached))
                return cached;

            var gate = CountGates.GetOrAdd((companyId, extensionId), _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(cancellationToken);
            try
            {
                if (_cache.TryGetValue(cacheKey, out cached))
                    return cached;

                var count = await provider.CountOrdersAsync(companyId, startUtc, endUtc, cancellationToken);
                return _cache.Set(cacheKey, count, OrderCountCacheDuration);
            }
            finally
            {
                gate.Release();
            }
        }

        /// <summary>Extension'ın sağlayıcısı; desteklenmiyorsa ya da şirkette kapalıysa hata fırlatılır.</summary>
        private async Task<IOrderTrackingOrderProvider> ResolveProviderAsync(
            Guid companyId,
            Guid extensionId,
            CancellationToken cancellationToken)
        {
            var extension = await _extensionDefinitionRepository
                .GetWhere(x => x.Id == extensionId, tracking: false)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.OrderTrackingExtensionNotFound;

            var providerCode = OrderTrackingProviderCodes.Normalize(extension.Code);
            if (!_providers.TryGetValue(providerCode, out var provider))
                throw AppErrors.OrderTrackingProviderNotSupported(providerCode);

            var isEnabled = await _companyExtensionRepository
                .GetWhere(x => x.CompanyId == companyId && x.ExtensionId == extensionId && x.IsEnabled, tracking: false)
                .AnyAsync(cancellationToken);

            if (!isEnabled)
                throw AppErrors.OrderTrackingExtensionNotEnabled(providerCode);

            return provider;
        }
    }
}
