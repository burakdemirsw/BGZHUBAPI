#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.OrderTracking
{
    /// <inheritdoc />
    public sealed class OrderRecommendationService : IOrderRecommendationService
    {
        /// <summary>Müşteri sayfayı yenileyince site yeniden okunmaz; fiyat ve stok en çok bu kadar eski olabilir.</summary>
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

        /// <summary>Okunamayan site kısa süre yeniden denenmez: her sayfa açılışı aynı hatayı beklemesin.</summary>
        private static readonly TimeSpan FailureCacheDuration = TimeSpan.FromMinutes(1);

        private readonly IMemoryCache _cache;
        private readonly ILogger<OrderRecommendationService> _logger;
        private readonly IReadOnlyDictionary<string, IOrderRecommendationProvider> _providers;

        public OrderRecommendationService(
            IMemoryCache cache,
            ILogger<OrderRecommendationService> logger,
            IEnumerable<IOrderRecommendationProvider> providers)
        {
            _cache = cache;
            _logger = logger;
            _providers = providers.ToDictionary(
                p => OrderTrackingProviderCodes.Normalize(p.ProviderCode),
                StringComparer.Ordinal);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<OrderRecommendedProduct>> GetAsync(
            Guid companyId,
            string extensionCode,
            OrderRecommendationQuery query,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);

            var providerCode = OrderTrackingProviderCodes.Normalize(extensionCode);
            if (!_providers.TryGetValue(providerCode, out var provider))
                return [];

            var cacheKey = (nameof(OrderRecommendationService), companyId, providerCode, query);
            if (_cache.TryGetValue(cacheKey, out IReadOnlyList<OrderRecommendedProduct>? cached) && cached is not null)
                return cached;

            try
            {
                var products = await provider.GetAsync(companyId, query, cancellationToken);
                return _cache.Set(cacheKey, products, CacheDuration);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Sipariş sayfasında önerilecek ürünler okunamadı. Company={CompanyId}, Provider={Provider}", companyId, providerCode);
                return _cache.Set(cacheKey, (IReadOnlyList<OrderRecommendedProduct>)[], FailureCacheDuration);
            }
        }
    }
}
