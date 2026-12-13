#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    public sealed class SubscriptionServiceGate(
        AIMessageDbContext context,
        IMemoryCache cache,
        IOptions<BillingOptions> billingOptions,
        ILogger<SubscriptionServiceGate> logger) : ISubscriptionServiceGate
    {
        private const string CacheKey = "billing:stopped-companies";
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);

        /// <inheritdoc />
        public async Task<IReadOnlySet<Guid>> GetStoppedCompanyIdsAsync(CancellationToken cancellationToken = default)
        {
            if (cache.TryGetValue(CacheKey, out IReadOnlySet<Guid>? cached) && cached is not null)
                return cached;

            try
            {
                var current = context.Subscriptions.WhereCurrent(DateTime.Now, billingOptions.Value.GraceDays);
                IReadOnlySet<Guid> stopped = (await context.Subscriptions
                    .Where(s => !current.Any(c => c.CompanyId == s.CompanyId))
                    .Select(s => s.CompanyId)
                    .Distinct()
                    .ToListAsync(cancellationToken)).ToHashSet();
                return cache.Set(CacheKey, stopped, CacheDuration);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Aboneliği biten şirketler okunamadı, işler durdurulmadı.");
                return new HashSet<Guid>();
            }
        }

        /// <inheritdoc />
        public async Task<bool> IsStoppedAsync(Guid companyId, CancellationToken cancellationToken = default) =>
            (await GetStoppedCompanyIdsAsync(cancellationToken)).Contains(companyId);
    }
}
