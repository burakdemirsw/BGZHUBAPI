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
        public async Task<List<Plan>> ResolvePlansAsync(Guid companyId, IReadOnlyCollection<Guid>? planIds, CancellationToken cancellationToken = default)
        {
            var ids = (planIds ?? []).Distinct().ToList();
            if (ids.Count == 0)
                throw AppErrors.LicenceRequired;

            var plans = await context.Plans.AsNoTracking()
                .Include(p => p.PlanApps)
                .Where(p => ids.Contains(p.Id))
                .OrderBy(p => p.SortOrder)
                .ToListAsync(cancellationToken);
            if (plans.Count != ids.Count)
                throw AppErrors.PlanNotFound;

            var now = DateTime.Now;
            var running = (await context.Subscriptions.AsNoTracking()
                .Include(s => s.Plan!).ThenInclude(p => p.PlanApps)
                .Where(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled && s.EndDate > now
                    && s.BillingPeriod != SubscriptionBillingPeriods.Trial)
                .ToListAsync(cancellationToken))
                .Select(s => s.Plan!)
                .ToList();
            foreach (var plan in plans)
            {
                var covering = plans.FirstOrDefault(other => other.Id != plan.Id && Covers(other, plan))
                    ?? running.FirstOrDefault(other => Covers(other, plan) && !Covers(plan, other));
                if (covering is not null)
                    throw AppErrors.LicenceAlreadyCovered(plan.Name, covering.Name);
            }
            return plans;
        }

        /// <inheritdoc />
        public async Task<Guid> ApplyPlanAsync(Guid companyId, Guid planId, string billingPeriod, DateTime? endDate = null, CancellationToken cancellationToken = default)
        {
            var now = DateTime.Now;
            var plan = await context.Plans.AsNoTracking().Include(p => p.PlanApps).FirstOrDefaultAsync(p => p.Id == planId, cancellationToken)
                ?? throw AppErrors.PlanNotFound;

            var activeRows = await context.Subscriptions
                .Include(s => s.Plan!).ThenInclude(p => p.PlanApps)
                .Where(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled)
                .OrderByDescending(s => s.EndDate)
                .ToListAsync(cancellationToken);

            var current = activeRows.FirstOrDefault(s => s.PlanId == planId && s.EndDate > now);
            if (current is not null)
            {
                current.EndDate = endDate ?? AddPeriod(current.EndDate, billingPeriod, plan);
                current.BillingPeriod = billingPeriod;
                current.UpdatedDate = now;
                CloseRows(activeRows.Where(s => s.PlanId == planId && s != current), now);
                await context.SaveChangesAsync(cancellationToken);
                return current.Id;
            }

            var replaced = activeRows.Where(s => IsReplacedBy(s, plan, now)).ToList();
            var end = endDate ?? AddPeriod(now, billingPeriod, plan).AddDays(CreditDays(replaced, plan, billingPeriod, now));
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

            CloseRows(replaced, now);
            context.Subscriptions.Add(subscription);
            await context.SaveChangesAsync(cancellationToken);
            return subscription.Id;
        }

        /// <inheritdoc />
        public async Task AssignAsync(AssignSubscriptionRequest request, Guid userId, CancellationToken cancellationToken = default)
        {
            if (!await context.Companies.AnyAsync(c => c.Id == request.CompanyId, cancellationToken))
                throw AppErrors.CompanyNotFound;
            var plans = await ResolvePlansAsync(request.CompanyId, request.PlanIds, cancellationToken);

            if (plans.Any(p => !p.IsTrial) && !SubscriptionBillingPeriods.IsPayable(request.BillingPeriod))
                throw AppErrors.BillingPeriodInvalid;
            if (request.EndDate is { } end && end <= DateTime.Now)
                throw AppErrors.SubscriptionEndDateInvalid;
            if (request.EndDate is null && plans.Any(p => p.IsTrial && p.TrialDays <= 0))
                throw AppErrors.TrialEndDateRequired;
            if (request.PaidAmount is < 0)
                throw AppErrors.PaymentAmountInvalid;

            var subscriptionIds = new List<Guid>();
            SubscriptionPayment? payment = null;
            await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                context.ChangeTracker.Clear();
                subscriptionIds.Clear();
                await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

                foreach (var plan in plans)
                    subscriptionIds.Add(await ApplyPlanAsync(request.CompanyId, plan.Id, PeriodOf(request, plan), request.EndDate, cancellationToken));

                payment = request.PaidAmount is > 0 ? BuildManualPayment(request, plans, userId) : null;
                if (payment is not null)
                {
                    payment.SubscriptionId = subscriptionIds.Count == 1 ? subscriptionIds[0] : null;
                    context.SubscriptionPayments.Add(payment);
                    context.SubscriptionPaymentItems.AddRange(plans.Select((plan, i) =>
                        SubscriptionPaymentItems.ForPlan(payment, plan, PeriodOf(request, plan), subscriptionId: subscriptionIds[i])));
                    await context.SaveChangesAsync(cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            });

            await mailer.PlansAppliedAsync(subscriptionIds, cancellationToken);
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

        private static string PeriodOf(AssignSubscriptionRequest request, Plan plan) =>
            plan.IsTrial ? SubscriptionBillingPeriods.Trial : request.BillingPeriod;

        private static SubscriptionPayment BuildManualPayment(AssignSubscriptionRequest request, List<Plan> plans, Guid userId)
        {
            var now = DateTime.Now;
            var period = PeriodOf(request, plans.Find(p => !p.IsTrial) ?? plans[0]);
            return new SubscriptionPayment
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                PlanId = plans.Count == 1 ? plans[0].Id : null,
                BillingPeriod = period,
                Description = BillingText.PlanDescription(plans.Select(p => p.Name), period),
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

        internal static decimal PriceOf(Plan plan, string billingPeriod) =>
            billingPeriod == SubscriptionBillingPeriods.Yearly ? plan.PriceYearly : plan.PriceMonthly;

        /// <summary>Lisans, diğerinin açtığı bütün uygulamaları açıyor mu.</summary>
        private static bool Covers(Plan plan, Plan other) =>
            other.PlanApps.All(o => plan.PlanApps.Any(a => string.Equals(a.AppCode, o.AppCode, StringComparison.OrdinalIgnoreCase)));

        /// <summary>
        /// Yeni lisans alınınca kapanacak mı: bütün uygulamaları yeni lisansta olanlar ve ücretli lisans alınınca süresi dolmuş
        /// deneme. Deneme, süren ücretli lisansı kapatmaz.
        /// </summary>
        private static bool IsReplacedBy(SubscriptionEntity row, Plan plan, DateTime now)
        {
            var isTrialRow = row.BillingPeriod == SubscriptionBillingPeriods.Trial;
            var isRunning = row.EndDate > now;
            if (plan.IsTrial && !isTrialRow && isRunning)
                return false;
            return row.Plan is null || Covers(plan, row.Plan) || (isTrialRow && !isRunning && !plan.IsTrial);
        }

        private static DateTime AddPeriod(DateTime from, string billingPeriod, Plan plan) => billingPeriod switch
        {
            SubscriptionBillingPeriods.Yearly => from.AddYears(1),
            SubscriptionBillingPeriods.Trial => from.AddDays(plan.TrialDays),
            _ => from.AddMonths(1)
        };

        /// <summary>
        /// Kapanan lisansların kalan günlerinin yeni lisanstaki karşılığı (örn. 50'lik lisanstan kalan 10 gün, 250'likte 2 gün).
        /// Denemeden ya da farklı para biriminden geçişte hak aktarılmaz.
        /// </summary>
        private static int CreditDays(IEnumerable<SubscriptionEntity> replaced, Plan newPlan, string newPeriod, DateTime now)
        {
            var newDaily = DailyPrice(newPlan, newPeriod);
            if (newDaily <= 0)
                return 0;
            var remainingValue = replaced
                .Where(s => s.EndDate > now && s.BillingPeriod != SubscriptionBillingPeriods.Trial && s.Plan is not null
                    && string.Equals(s.Plan.CurrencyCode, newPlan.CurrencyCode, StringComparison.OrdinalIgnoreCase))
                .Sum(s => (decimal)(s.EndDate - now).TotalDays * DailyPrice(s.Plan!, s.BillingPeriod));
            return (int)Math.Floor(remainingValue / newDaily);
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
        private const int MaxDescriptionLength = 200;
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

        /// <summary>"E-Ticaret SMS, AI Sohbet · Aylık"; adlar sığmazsa "5 lisans · Aylık".</summary>
        public static string PlanDescription(IEnumerable<string> planNames, string billingPeriod) =>
            PlanDescription(planNames, billingPeriod, MaxDescriptionLength);

        /// <summary>Sepetin açıklaması: "E-Ticaret SMS, AI Sohbet · Aylık + AI kredisi · 250 kredi"; olmayan kısım yazılmaz.</summary>
        public static string CartDescription(IReadOnlyCollection<string> planNames, string? billingPeriod, decimal? credits)
        {
            const string separator = " + ";
            var creditText = credits is { } value ? CreditDescription(value) : string.Empty;
            if (planNames.Count == 0)
                return creditText;

            var period = billingPeriod ?? SubscriptionBillingPeriods.Monthly;
            return creditText.Length == 0
                ? PlanDescription(planNames, period)
                : PlanDescription(planNames, period, MaxDescriptionLength - separator.Length - creditText.Length) + separator + creditText;
        }

        private static string PlanDescription(IEnumerable<string> planNames, string billingPeriod, int maxLength)
        {
            var names = planNames.ToList();
            var text = $"{string.Join(", ", names)} · {PeriodName(billingPeriod)}";
            return text.Length <= maxLength ? text : $"{names.Count} lisans · {PeriodName(billingPeriod)}";
        }

        private static string PeriodName(string billingPeriod) => billingPeriod switch
        {
            SubscriptionBillingPeriods.Yearly => "Yıllık",
            SubscriptionBillingPeriods.Trial => "Deneme",
            _ => "Aylık"
        };
    }
}
