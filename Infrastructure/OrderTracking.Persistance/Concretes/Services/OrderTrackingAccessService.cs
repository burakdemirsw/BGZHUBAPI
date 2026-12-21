#nullable enable
using System;
using System.Security.Cryptography;
using Domain.Exceptions;
using Microsoft.Extensions.Caching.Memory;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;

namespace OrderTracking.Persistance.Concretes.Services
{
    /// <summary>
    /// Erişim anahtarı tahmin edilemeyen rastgele bir değerdir; karşılığındaki sipariş sunucu belleğinde, süresi kadar tutulur.
    /// </summary>
    public class OrderTrackingAccessService : IOrderTrackingAccessService
    {
        /// <summary>Doğrulamadan sonra müşterinin sayfada kalabileceği süre (iade talebi açmak dahil); dolunca yeniden doğrular.</summary>
        private static readonly TimeSpan Lifetime = TimeSpan.FromHours(2);

        private const string CacheKeyPrefix = "order-tracking-access:";

        private readonly IMemoryCache _cache;

        public OrderTrackingAccessService(IMemoryCache cache)
        {
            _cache = cache;
        }

        public OrderTrackingAccessToken Issue(Guid companyId, Guid extensionId, string orderNumber)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var expireDate = DateTime.UtcNow.Add(Lifetime);

            _cache.Set(CacheKeyPrefix + token, new OrderAccess(companyId, extensionId, NormalizeOrderNumber(orderNumber)), expireDate);

            return new OrderTrackingAccessToken(token, expireDate);
        }

        public void Ensure(string? token, Guid companyId, Guid extensionId, string orderNumber)
        {
            var normalizedToken = token?.Trim();
            if (string.IsNullOrEmpty(normalizedToken)
                || !_cache.TryGetValue(CacheKeyPrefix + normalizedToken, out OrderAccess? access)
                || access is null
                || access.CompanyId != companyId
                || access.ExtensionId != extensionId
                || !string.Equals(access.OrderNumber, NormalizeOrderNumber(orderNumber), StringComparison.Ordinal))
            {
                throw AppErrors.OrderTrackingAccessRequired;
            }
        }

        private static string NormalizeOrderNumber(string? orderNumber) =>
            (orderNumber ?? string.Empty).Trim().ToUpperInvariant();

        private sealed record OrderAccess(Guid CompanyId, Guid ExtensionId, string OrderNumber);
    }
}
