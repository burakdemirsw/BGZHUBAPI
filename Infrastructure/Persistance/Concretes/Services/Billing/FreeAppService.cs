#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    public sealed class FreeAppService(AIMessageDbContext context, IMemoryCache cache) : IFreeAppService
    {
        private const string CacheKey = "billing:free-apps";
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);

        /// <inheritdoc />
        public async Task<IReadOnlySet<string>> GetAppCodesAsync(CancellationToken cancellationToken = default)
        {
            if (cache.TryGetValue(CacheKey, out IReadOnlySet<string>? cached) && cached is not null)
                return cached;

            // Plan.IsFree ile aynı kural; sorguya çevrilsin diye açık yazılır.
            var codes = (await context.Plans.AsNoTracking()
                    .Where(p => p.IsActive && !p.IsTrial && !p.IsCustomPrice && p.PriceMonthly == 0 && p.PriceYearly == 0)
                    .SelectMany(p => p.PlanApps)
                    .Select(a => a.AppCode)
                    .ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            return cache.Set<IReadOnlySet<string>>(CacheKey, codes, CacheDuration);
        }

        /// <inheritdoc />
        public void Invalidate() => cache.Remove(CacheKey);
    }
}
