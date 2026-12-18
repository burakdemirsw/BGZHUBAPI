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
        IFreeAppService freeApps,
        IMemoryCache cache,
        IOptions<BillingOptions> billingOptions,
        ILogger<SubscriptionServiceGate> logger) : ISubscriptionServiceGate
    {
        private const string CacheKey = "billing:company-licences";
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);

        /// <param name="Known">Aboneliği olmuş bütün şirketler.</param>
        /// <param name="Current">Geçerli lisansı olanlar.</param>
        private sealed record Licences(HashSet<Guid> Known, HashSet<Guid> Current, HashSet<(Guid CompanyId, string AppCode)> Apps)
        {
            public bool IsStopped(Guid companyId, string? appCode) =>
                Known.Contains(companyId) && !(appCode is null ? Current.Contains(companyId) : Apps.Contains((companyId, appCode)));
        }

        /// <inheritdoc />
        public async Task<IReadOnlySet<Guid>> GetStoppedCompanyIdsAsync(string? appCode, CancellationToken cancellationToken = default) =>
            !await IsFreeAsync(appCode, cancellationToken) && await GetLicencesAsync(cancellationToken) is { } licences
                ? licences.Known.Where(companyId => licences.IsStopped(companyId, appCode)).ToHashSet()
                : new HashSet<Guid>();

        /// <inheritdoc />
        public async Task<bool> IsStoppedAsync(Guid companyId, string? appCode, CancellationToken cancellationToken = default) =>
            !await IsFreeAsync(appCode, cancellationToken)
            && await GetLicencesAsync(cancellationToken) is { } licences && licences.IsStopped(companyId, appCode);

        /// <summary>Ücretsiz uygulamanın işleri lisanssız çalışır; liste okunamazsa iş durdurulmaz (lisanslar gibi).</summary>
        private async Task<bool> IsFreeAsync(string? appCode, CancellationToken cancellationToken)
        {
            if (appCode is null)
                return false;
            try
            {
                return (await freeApps.GetAppCodesAsync(cancellationToken)).Contains(appCode);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Ücretsiz uygulamalar okunamadı, işler durdurulmadı.");
                return true;
            }
        }

        private async Task<Licences?> GetLicencesAsync(CancellationToken cancellationToken)
        {
            if (cache.TryGetValue(CacheKey, out Licences? cached) && cached is not null)
                return cached;

            try
            {
                var known = await context.Subscriptions.Select(s => s.CompanyId).Distinct().ToListAsync(cancellationToken);
                var current = await context.Subscriptions.AsNoTracking()
                    .WhereCurrent(DateTime.Now, billingOptions.Value.GraceDays)
                    .Select(s => new { s.CompanyId, AppCodes = s.Plan!.PlanApps.Select(a => a.AppCode).ToList() })
                    .ToListAsync(cancellationToken);
                return cache.Set(CacheKey, new Licences(
                    known.ToHashSet(),
                    current.Select(s => s.CompanyId).ToHashSet(),
                    current.SelectMany(s => s.AppCodes.Select(code => (s.CompanyId, code))).ToHashSet()), CacheDuration);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Şirketlerin lisansları okunamadı, işler durdurulmadı.");
                return null;
            }
        }
    }
}
