#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;
using SubscriptionEntity = Domain.Entities.Subscription;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    public sealed class SubscriptionLifecycleService(AIMessageDbContext context, ISubscriptionMailer mailer) : ISubscriptionLifecycleService
    {
        /// <inheritdoc />
        public async Task<Guid> ApplyPlanAsync(Guid companyId, Guid planId, string billingPeriod, DateTime? endDate = null, CancellationToken cancellationToken = default)
        {
            var now = DateTime.Now;
            var plan = await context.Plans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == planId, cancellationToken)
                ?? throw AppErrors.PlanNotFound;

            var activeRows = await context.Subscriptions
                .Include(s => s.Plan)
                .Where(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled)
                .OrderByDescending(s => s.EndDate)
                .ToListAsync(cancellationToken);
            var current = activeRows.FirstOrDefault();

            if (current is not null && current.EndDate > now && current.PlanId == planId)
            {
                current.EndDate = endDate ?? AddPeriod(current.EndDate, billingPeriod, plan);
                current.BillingPeriod = billingPeriod;
                current.UpdatedDate = now;
                CloseRows(activeRows.Skip(1), now);
                await context.SaveChangesAsync(cancellationToken);
                return current.Id;
            }

            var end = endDate ?? AddPeriod(now, billingPeriod, plan);
            if (endDate is null && current is not null && current.EndDate > now)
                end = end.AddDays(CreditDays(current, plan, billingPeriod, now));

            var subscription = new SubscriptionEntity
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                PlanId = planId,
                StartDate = now,
                EndDate = end,
                BillingPeriod = billingPeriod,
                TotalMessageLimit = plan.MaxMessageCount,
                RemainMessageCount = plan.MaxMessageCount,
                IsActive = true,
                CreatedDate = now,
                UpdatedDate = now
            };

            CloseRows(activeRows, now);
            context.Subscriptions.Add(subscription);
            await context.SaveChangesAsync(cancellationToken);
            return subscription.Id;
        }

        /// <inheritdoc />
        public async Task AssignAsync(AssignSubscriptionRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            var plan = await context.Plans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PlanId, cancellationToken)
                ?? throw AppErrors.PlanNotFound;
            if (!await context.Companies.AnyAsync(c => c.Id == request.CompanyId, cancellationToken))
                throw AppErrors.CompanyNotFound;

            var period = plan.IsTrial ? SubscriptionBillingPeriods.Trial : request.BillingPeriod;
            if (!plan.IsTrial && !SubscriptionBillingPeriods.IsPayable(period))
                throw AppErrors.BillingPeriodInvalid;
            if (request.EndDate is { } end && end <= DateTime.Now)
                throw AppErrors.SubscriptionEndDateInvalid;
            if (plan.IsTrial && request.EndDate is null && plan.TrialDays <= 0)
                throw AppErrors.TrialEndDateRequired;
            if (request.PaidAmount is < 0)
                throw AppErrors.PaymentAmountInvalid;

            var subscriptionId = Guid.Empty;
            SubscriptionPayment? payment = null;
            await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                context.ChangeTracker.Clear();
                await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

                subscriptionId = await ApplyPlanAsync(request.CompanyId, plan.Id, period, request.EndDate, cancellationToken);
                if (request.PaidAmount is > 0)
                {
                    payment = BuildManualPayment(request, plan, period, subscriptionId, userId);
                    context.SubscriptionPayments.Add(payment);
                    await context.SaveChangesAsync(cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            });

            await mailer.PlanAppliedAsync(subscriptionId, cancellationToken);
            if (payment is not null)
                await mailer.PaymentReceivedAsync(payment.Id, cancellationToken);
        }

        /// <inheritdoc />
        public async Task StartTrialIfConfiguredAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var plan = await context.Plans.AsNoTracking()
                .Where(p => p.IsActive && p.IsTrial && p.TrialDays > 0)
                .OrderBy(p => p.SortOrder)
                .FirstOrDefaultAsync(cancellationToken);
            if (plan is null || await context.Subscriptions.AnyAsync(s => s.CompanyId == companyId, cancellationToken))
                return;

            try
            {
                await ApplyPlanAsync(companyId, plan.Id, SubscriptionBillingPeriods.Trial, cancellationToken: cancellationToken);
            }
            catch
            {
                // Yazılamayan abonelik izlemede kalırsa çağıranın sonraki kaydı (yeni kullanıcı) da onunla birlikte hata verir
                foreach (var entry in context.ChangeTracker.Entries<SubscriptionEntity>().ToList())
                    entry.State = EntityState.Detached;
                throw;
            }
        }

        private static SubscriptionPayment BuildManualPayment(
            AssignSubscriptionRequest request, Plan plan, string period, Guid subscriptionId, Guid userId)
        {
            var now = DateTime.Now;
            return new SubscriptionPayment
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                SubscriptionId = subscriptionId,
                PlanId = plan.Id,
                BillingPeriod = period,
                Description = BillingText.PlanDescription(plan.Name, period),
                Amount = request.PaidAmount!.Value,
                Currency = "TRY",
                PaymentMethod = BillingText.ManualPaymentMethod(request.PaymentMethod),
                PaymentDate = now,
                Status = SubscriptionPaymentStatuses.Paid,
                IsSuccess = true,
                UserId = userId,
                CreatedDate = now,
                UpdatedDate = now
            };
        }

        private static DateTime AddPeriod(DateTime from, string billingPeriod, Plan plan) => billingPeriod switch
        {
            SubscriptionBillingPeriods.Yearly => from.AddYears(1),
            SubscriptionBillingPeriods.Trial => from.AddDays(plan.TrialDays),
            _ => from.AddMonths(1)
        };

        /// <summary>
        /// Eski paketin kalan günlerinin yeni paketteki karşılığı (örn. 150'lik paketten kalan 10 gün, 300'lük pakette 5 gün).
        /// Denemeden ya da farklı para biriminden geçişte hak aktarılmaz.
        /// </summary>
        private static int CreditDays(SubscriptionEntity current, Plan newPlan, string newPeriod, DateTime now)
        {
            if (current.Plan is not { } oldPlan || current.BillingPeriod == SubscriptionBillingPeriods.Trial
                || !string.Equals(oldPlan.CurrencyCode, newPlan.CurrencyCode, StringComparison.OrdinalIgnoreCase))
                return 0;

            var oldDaily = DailyPrice(oldPlan, current.BillingPeriod);
            var newDaily = DailyPrice(newPlan, newPeriod);
            return oldDaily <= 0 || newDaily <= 0
                ? 0
                : (int)Math.Floor((decimal)(current.EndDate - now).TotalDays * oldDaily / newDaily);
        }

        private static decimal DailyPrice(Plan plan, string billingPeriod) =>
            billingPeriod == SubscriptionBillingPeriods.Yearly ? plan.PriceYearly / 365m : plan.PriceMonthly / 30m;

        private static void CloseRows(IEnumerable<SubscriptionEntity> rows, DateTime now)
        {
            foreach (var row in rows)
            {
                row.IsActive = false;
                row.UpdatedDate = now;
            }
        }
    }

    internal static class BillingText
    {
        private const int MaxPaymentMethodLength = 50;
        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        public static string Credits(decimal credits) => credits.ToString("#,##0.##", Turkish);

        public static string CreditDescription(decimal credits) => $"AI kredisi · {Credits(credits)} kredi";

        /// <summary>Sistem Yöneticisi'nin yazdığı ödeme yöntemi; boşsa havale.</summary>
        public static string ManualPaymentMethod(string? method)
        {
            var value = method?.Trim();
            if (string.IsNullOrEmpty(value))
                return "Havale / EFT";
            return value.Length > MaxPaymentMethodLength ? value[..MaxPaymentMethodLength] : value;
        }

        public static string PlanDescription(string planName, string billingPeriod) => $"{planName} · {PeriodName(billingPeriod)}";

        private static string PeriodName(string billingPeriod) => billingPeriod switch
        {
            SubscriptionBillingPeriods.Yearly => "Yıllık",
            SubscriptionBillingPeriods.Trial => "Deneme",
            _ => "Aylık"
        };
    }
}
