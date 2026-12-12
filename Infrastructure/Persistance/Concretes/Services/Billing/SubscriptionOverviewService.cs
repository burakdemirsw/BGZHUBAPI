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
        IAiAnswerCounter answerCounter,
        IRoleUserService roleUserService,
        IPayTrClient payTrClient,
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
            var subscription = await GetLatestAsync(companyId, cancellationToken);
            var plan = subscription?.Plan;
            var userCount = await context.Users.CountAsync(u => u.CompanyId == companyId && !u.IsBlocked, cancellationToken);
            var websiteCount = await context.CompanyExtensions
                .CountAsync(e => e.CompanyId == companyId && e.IsEnabled && e.Extension.CategoryCode == WebsiteCategoryCode, cancellationToken);
            var canPurchase = await roleUserService.IsInRoleAsync(userId, RoleNames.CompanyAdmin, cancellationToken)
                || await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);

            return new SubscriptionOverviewResponse(
                StateOf(subscription, now),
                company.Name,
                subscription?.PlanId,
                plan?.Name,
                subscription?.BillingPeriod,
                subscription?.StartDate,
                subscription?.EndDate,
                DaysRemaining(subscription, now),
                plan?.PlanApps.Select(a => a.AppCode).ToList() ?? new List<string>(),
                await GetQuotaAsync(subscription, now, cancellationToken),
                plan?.MaxUserCount ?? 0,
                userCount,
                plan?.MaxConnectedWebsites ?? 0,
                websiteCount,
                canPurchase,
                payTrClient.IsConfigured,
                _billing.VatRate,
                company.Phone,
                company.Address);
        }

        /// <inheritdoc />
        public async Task<SubscriptionStateResponse> GetStateAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var now = DateTime.Now;
            var subscription = await GetLatestAsync(companyId, cancellationToken);
            var quota = await GetQuotaAsync(subscription, now, cancellationToken);
            return new SubscriptionStateResponse(
                StateOf(subscription, now),
                subscription?.Plan?.Name,
                subscription?.EndDate,
                DaysRemaining(subscription, now),
                quota?.IsExhausted ?? false);
        }

        /// <inheritdoc />
        public async Task<bool> CanUseAppAsync(Guid userId, string appCode, CancellationToken cancellationToken = default)
        {
            if (!_billing.EnforceAccess)
                return true;

            var allowedApps = await cache.GetOrCreateAsync($"billing:apps:{userId}", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = AccessCacheDuration;
                if (await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken))
                    return null; // bütün uygulamalar

                var companyId = await GetCompanyIdAsync(userId, cancellationToken);
                var subscription = await GetLatestAsync(companyId, cancellationToken);
                return subscription?.Plan is null || subscription.EndDate.AddDays(_billing.GraceDays) < DateTime.Now
                    ? new HashSet<string>()
                    : subscription.Plan.PlanApps.Select(a => a.AppCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
            });
            return allowedApps is null || allowedApps.Contains(appCode);
        }

        private Task<SubscriptionEntity?> GetLatestAsync(Guid companyId, CancellationToken cancellationToken) =>
            context.Subscriptions.AsNoTracking()
                .Include(s => s.Plan!).ThenInclude(p => p.PlanApps)
                .Where(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled)
                .OrderByDescending(s => s.EndDate)
                .FirstOrDefaultAsync(cancellationToken);

        private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        {
            var companyId = await context.Users.Where(u => u.Id == userId).Select(u => u.CompanyId).FirstOrDefaultAsync(cancellationToken);
            return companyId is { } id && id != Guid.Empty ? id : throw AppErrors.CompanyNotFound;
        }

        private async Task<AiAnswerQuota?> GetQuotaAsync(SubscriptionEntity? subscription, DateTime now, CancellationToken cancellationToken)
        {
            if (subscription?.Plan is not { } plan || subscription.EndDate < now)
                return null;

            var days = await answerCounter.GetDailyCountsAsync(subscription.CompanyId, subscription.StartDate, cancellationToken);
            return AiQuotaCalculator.Calculate(subscription.StartDate, now, plan.MaxMessageCount, subscription.ExtraAnswerCount, days);
        }

        private string StateOf(SubscriptionEntity? subscription, DateTime now)
        {
            if (subscription is null) return SubscriptionStates.None;
            if (subscription.EndDate < now) return SubscriptionStates.Expired;
            if (subscription.EndDate < now.AddDays(_billing.ExpiringSoonDays)) return SubscriptionStates.Expiring;
            return subscription.BillingPeriod == SubscriptionBillingPeriods.Trial ? SubscriptionStates.Trial : SubscriptionStates.Active;
        }

        private static int DaysRemaining(SubscriptionEntity? subscription, DateTime now) =>
            subscription is null ? 0 : Math.Max(0, (int)Math.Ceiling((subscription.EndDate - now).TotalDays));
    }
}
