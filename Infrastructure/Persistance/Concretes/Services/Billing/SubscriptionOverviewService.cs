#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.RoleUser;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Persistance.Context;
using SubscriptionEntity = Domain.Entities.Subscription;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    public sealed class SubscriptionOverviewService(
        AIMessageDbContext context,
        IAiCreditService creditService,
        IAiCreditSettingsService creditSettings,
        IRoleUserService roleUserService,
        IPayTrSettingsService payTrSettings,
        ISubscriptionBankAccountService bankAccounts,
        ISubscriptionCardService cards,
        IFreeAppService freeApps,
        IMemoryCache cache,
        IOptions<BillingOptions> billingOptions) : ISubscriptionOverviewService
    {
        private const string WebsiteCategoryCode = "website";
        private static readonly TimeSpan AccessCacheDuration = TimeSpan.FromSeconds(60);

        private readonly BillingOptions _billing = billingOptions.Value;

        /// <inheritdoc />
        public async Task<SubscriptionOverviewResponse> GetOverviewAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var company = await context.Companies.AsNoTracking()
                .Where(c => c.Id == companyId)
                .Select(c => new { c.Name, c.Phone, c.Address })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.CompanyNotFound;

            var now = DateTime.Now;
            var subscriptions = await GetActiveAsync(companyId, cancellationToken);
            var running = subscriptions.Where(s => s.EndDate > now).ToList();
            var appCodes = WithFreeApps(AppCodesOf(running), await freeApps.GetAppCodesAsync(cancellationToken));
            var userCount = await context.Users.CountAsync(u => u.CompanyId == companyId && !u.IsBlocked, cancellationToken);
            var websiteCount = await context.CompanyExtensions
                .CountAsync(e => e.CompanyId == companyId && e.IsEnabled && e.Extension.CategoryCode == WebsiteCategoryCode, cancellationToken);
            var isSystemAdmin = await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
            var canPurchase = isSystemAdmin || await roleUserService.IsInRoleAsync(userId, RoleNames.CompanyAdmin, cancellationToken);
            var payTr = await payTrSettings.GetAsync(cancellationToken);
            var email = await context.Users.Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(cancellationToken);
            var isSimulation = payTr.IsSimulationFor(email);

            return new SubscriptionOverviewResponse(
                StateOf(SummaryRows(subscriptions, now), now),
                company.Name,
                subscriptions.Where(s => s.EndDate > now || !IsTrial(s) || running.Count == 0).Select(s => new SubscriptionLicenceResponse(
                    s.PlanId, s.Plan!.Name, StateOf([s], now), s.BillingPeriod, s.StartDate, s.EndDate, DaysRemaining(s.EndDate, now), AppCodesOf([s]),
                    s.Plan.Code, s.Id, s.IsAutoRenew, s.EndDate > now && SubscriptionAutoRenewRules.CanAutoRenew(s))).ToList(),
                appCodes,
                VisibleCredit(await creditService.GetStatusAsync(companyId, cancellationToken), appCodes),
                await creditSettings.GetLoadOptionsAsync(cancellationToken),
                WidestLimit(running.Select(s => s.Plan!.MaxUserCount)),
                userCount,
                WidestLimit(running.Select(s => s.Plan!.MaxConnectedWebsites)),
                websiteCount,
                canPurchase,
                isSimulation || payTr.IsOpenFor(isSystemAdmin),
                _billing.VatRate,
                company.Phone,
                company.Address,
                isSimulation,
                await bankAccounts.GetActiveAsync(cancellationToken),
                // Kart kaydı gerçek PayTR'dedir: deneme ortamındaki kullanıcıya açılmaz; kayıtlı kart kapalıyken de silinebilsin diye döner
                new SubscriptionAutoRenewInfo(!isSimulation && payTr.IsAutoRenewOpenFor(isSystemAdmin), await cards.GetAsync(companyId, cancellationToken)));
        }

        /// <inheritdoc />
        public async Task<SubscriptionStateResponse> GetStateAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var now = DateTime.Now;
            var subscriptions = await GetActiveAsync(companyId, cancellationToken);
            var summary = SummaryRows(subscriptions, now);
            var endDate = summary.Count == 0 ? (DateTime?)null : summary.Min(s => s.EndDate);
            var appCodes = WithFreeApps(AppCodesOf(subscriptions.Where(s => s.EndDate > now)), await freeApps.GetAppCodesAsync(cancellationToken));
            var credit = VisibleCredit(await creditService.GetStatusAsync(companyId, cancellationToken), appCodes);
            return new SubscriptionStateResponse(
                StateOf(summary, now),
                summary.Count == 1 ? summary[0].Plan!.Name : summary.Count > 1 ? $"{summary.Count} lisans" : null,
                endDate,
                endDate is { } end ? DaysRemaining(end, now) : 0,
                credit?.IsLow ?? false,
                credit?.IsExhausted ?? false,
                credit,
                appCodes);
        }

        /// <inheritdoc />
        public async Task<bool> CanUseAppAsync(Guid userId, string appCode, CancellationToken cancellationToken = default)
        {
            if (!_billing.EnforceAccess || (await freeApps.GetAppCodesAsync(cancellationToken)).Contains(appCode))
                return true;

            var allowedApps = await cache.GetOrCreateAsync($"billing:apps:{userId}", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = AccessCacheDuration;
                if (await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken))
                    return null; // bütün uygulamalar

                var companyId = await GetCompanyIdAsync(userId, cancellationToken);
                return (await context.Subscriptions
                    .Where(s => s.CompanyId == companyId)
                    .WhereCurrent(DateTime.Now, _billing.GraceDays)
                    .SelectMany(s => s.Plan!.PlanApps)
                    .Select(a => a.AppCode)
                    .ToListAsync(cancellationToken)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            });
            return allowedApps is null || allowedApps.Contains(appCode);
        }

        /// <summary>İptal edilmemiş lisanslar (süresi dolup yenilenmeyen dahil), bitişi en yakın olan önce.</summary>
        private Task<List<SubscriptionEntity>> GetActiveAsync(Guid companyId, CancellationToken cancellationToken) =>
            context.Subscriptions.AsNoTracking()
                .Include(s => s.Plan!).ThenInclude(p => p.PlanApps)
                .Where(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled)
                .OrderBy(s => s.EndDate)
                .ToListAsync(cancellationToken);

        private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        {
            var companyId = await context.Users.Where(u => u.Id == userId).Select(u => u.CompanyId).FirstOrDefaultAsync(cancellationToken);
            return companyId is { } id && id != Guid.Empty ? id : throw AppErrors.CompanyNotFound;
        }

        /// <summary>
        /// Genel durumu belirleyen lisanslar: süren ücretliler; yoksa süren deneme; o da yoksa en son biten. Ücretli lisansı olan
        /// müşteriye denemenin bitişi uyarı olarak gösterilmez.
        /// </summary>
        private static List<SubscriptionEntity> SummaryRows(List<SubscriptionEntity> subscriptions, DateTime now)
        {
            var running = subscriptions.Where(s => s.EndDate > now).ToList();
            var paid = running.Where(s => !IsTrial(s)).ToList();
            if (paid.Count > 0) return paid;
            return running.Count > 0 ? running : subscriptions.TakeLast(1).ToList();
        }

        private string StateOf(List<SubscriptionEntity> rows, DateTime now)
        {
            if (rows.Count == 0) return SubscriptionStates.None;
            var endDate = rows.Min(s => s.EndDate);
            if (endDate < now) return SubscriptionStates.Expired;
            if (endDate < now.AddDays(_billing.ExpiringSoonDays)) return SubscriptionStates.Expiring;
            return rows.All(IsTrial) ? SubscriptionStates.Trial : SubscriptionStates.Active;
        }

        private static bool IsTrial(SubscriptionEntity subscription) => subscription.BillingPeriod == SubscriptionBillingPeriods.Trial;

        private static List<string> AppCodesOf(IEnumerable<SubscriptionEntity> subscriptions) =>
            subscriptions.SelectMany(s => s.Plan!.PlanApps).Select(a => a.AppCode).Distinct().Order().ToList();

        /// <summary>Şirketin kullanabildiği uygulamalar: lisanslarınınkiler ve lisans gerektirmeyen ücretsiz uygulamalar.</summary>
        private static List<string> WithFreeApps(List<string> licensed, IReadOnlySet<string> free) =>
            licensed.Union(free, StringComparer.OrdinalIgnoreCase).Order().ToList();

        /// <summary>AI kullanmayan müşteriye kredi gösterilmez ("krediniz bitti" yazmaz); yüklediği kredi varsa gösterilir.</summary>
        private static AiCreditStatus? VisibleCredit(AiCreditStatus? credit, List<string> appCodes) =>
            credit is not null && (credit.LoadedCredits > 0 || appCodes.Any(AppCodes.UsesAi)) ? credit : null;

        /// <summary>Lisansların en geniş limiti; biri sınırsızsa (0) sınırsız.</summary>
        private static int WidestLimit(IEnumerable<int> limits)
        {
            var all = limits.ToList();
            return all.Count == 0 || all.Contains(0) ? 0 : all.Max();
        }

        private static int DaysRemaining(DateTime endDate, DateTime now) => Math.Max(0, (int)Math.Ceiling((endDate - now).TotalDays));
    }
}
