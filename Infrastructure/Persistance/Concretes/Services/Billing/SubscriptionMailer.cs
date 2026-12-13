#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.Mailing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistance.Context;
using SubscriptionEntity = Domain.Entities.Subscription;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    internal sealed class SubscriptionMailer(AIMessageDbContext context, IMailOutbox outbox, ILogger<SubscriptionMailer> logger) : ISubscriptionMailer
    {
        /// <summary>Servis açıldığında eskiden başlamış / bitmiş aboneliklere mail gitmesin diye geriye bakılan süre.</summary>
        private static readonly TimeSpan RecentWindow = TimeSpan.FromDays(2);

        /// <summary>Paket değişince eski satır, yenisiyle aynı anda kapatılır.</summary>
        private static readonly TimeSpan SameChangeWindow = TimeSpan.FromMinutes(1);
        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        /// <inheritdoc />
        public Task PlanAppliedAsync(Guid subscriptionId, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            if (await FindAsync(subscriptionId, cancellationToken) is not { } subscription)
                return;
            if (subscription.BillingPeriod == SubscriptionBillingPeriods.Trial)
            {
                await EnqueueTrialStartedAsync(subscription, cancellationToken);
                return;
            }

            var variables = VariablesOf(subscription);
            var code = MailTemplateCodes.SubscriptionStarted;
            if (subscription.UpdatedDate > subscription.CreatedDate)
            {
                code = MailTemplateCodes.SubscriptionRenewed; // satır yeni açılmadı, süresi uzadı
            }
            else if (await FindPreviousPlanNameAsync(subscription, cancellationToken) is { } previousPlanName)
            {
                code = MailTemplateCodes.SubscriptionChanged;
                variables[MailVariables.PreviousPlanName] = previousPlanName;
            }
            await outbox.EnqueueAsync(new AccountMail(subscription.CompanyId, code, variables), cancellationToken);
        });

        /// <inheritdoc />
        public Task CancelledAsync(Guid subscriptionId, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            if (await FindAsync(subscriptionId, cancellationToken) is not { } subscription)
                return;
            var variables = VariablesOf(subscription);
            variables[MailVariables.CancelDate] = DateText(subscription.CancelledDate ?? DateTime.Now);
            await outbox.EnqueueAsync(new AccountMail(subscription.CompanyId, MailTemplateCodes.SubscriptionCancelled, variables), cancellationToken);
        });

        /// <inheritdoc />
        public Task PaymentReceivedAsync(Guid paymentId, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            var payment = await context.SubscriptionPayments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);
            if (payment is null)
                return;
            await outbox.EnqueueAsync(new AccountMail(payment.CompanyId, MailTemplateCodes.PaymentReceived, new Dictionary<string, string>
            {
                [MailVariables.PaymentDescription] = payment.Description ?? "BGZHUB aboneliği",
                [MailVariables.PaymentAmount] = $"{payment.Amount.ToString("N2", Turkish)} {(payment.Currency == "TRY" ? "TL" : payment.Currency)}",
                [MailVariables.PaymentMethod] = payment.PaymentMethod ?? "—",
                [MailVariables.PaymentDate] = DateText(payment.PaymentDate)
            }, $"PAYMENT:{payment.Id:N}"), cancellationToken);
        });

        /// <inheritdoc />
        public Task AiCreditAlertAsync(Guid companyId, byte alertLevel, AiCreditStatus status, CancellationToken cancellationToken = default) =>
            GuardAsync(() => outbox.EnqueueAsync(new AccountMail(
                companyId,
                alertLevel == AiCreditAlertLevels.Exhausted ? MailTemplateCodes.AiCreditExhausted : MailTemplateCodes.AiCreditLow,
                new Dictionary<string, string> { [MailVariables.RemainingCredits] = BillingText.Credits(status.RemainingCredits) }), cancellationToken));

        /// <inheritdoc />
        public async Task<int> SendRemindersAsync(IReadOnlyCollection<int> reminderDays, CancellationToken cancellationToken = default)
        {
            var now = DateTime.Now;
            var recent = now - RecentWindow;
            var rows = await context.Subscriptions.AsNoTracking()
                .Include(s => s.Plan)
                .Where(s => s.IsActive && !s.IsCancelled && !s.Company!.IsBlocked && s.EndDate > recent)
                .ToListAsync(cancellationToken);

            var written = 0;
            foreach (var subscription in rows.GroupBy(s => s.CompanyId).Select(g => g.MaxBy(s => s.EndDate)!))
            {
                if (subscription.EndDate <= now)
                {
                    written += await outbox.EnqueueAsync(new AccountMail(
                        subscription.CompanyId, MailTemplateCodes.SubscriptionExpired, VariablesOf(subscription),
                        $"EXPIRED:{subscription.Id:N}:{DateKey(subscription.EndDate)}"), cancellationToken);
                    continue;
                }

                if (subscription.BillingPeriod == SubscriptionBillingPeriods.Trial && subscription.StartDate > recent)
                    written += await EnqueueTrialStartedAsync(subscription, cancellationToken);
                written += await EnqueueExpiringAsync(subscription, reminderDays, now, cancellationToken);
            }
            return written;
        }

        private async Task<int> EnqueueExpiringAsync(
            SubscriptionEntity subscription, IReadOnlyCollection<int> reminderDays, DateTime now, CancellationToken cancellationToken)
        {
            var daysLeft = (int)Math.Ceiling((subscription.EndDate - now).TotalDays);
            // 7 günlük denemeye başladığı gün "7 gün kaldı" yazılmaz
            var totalDays = (subscription.EndDate - subscription.StartDate).TotalDays;
            var reminder = reminderDays.Where(day => daysLeft <= day && day < totalDays).DefaultIfEmpty(0).Min();
            if (reminder == 0)
                return 0;

            var variables = VariablesOf(subscription);
            variables[MailVariables.DaysLeft] = daysLeft.ToString(CultureInfo.InvariantCulture);
            var code = subscription.BillingPeriod == SubscriptionBillingPeriods.Trial ? MailTemplateCodes.TrialExpiring : MailTemplateCodes.SubscriptionExpiring;
            return await outbox.EnqueueAsync(new AccountMail(
                subscription.CompanyId, code, variables, $"EXPIRING:{subscription.Id:N}:{DateKey(subscription.EndDate)}:{reminder}"), cancellationToken);
        }

        private Task<int> EnqueueTrialStartedAsync(SubscriptionEntity subscription, CancellationToken cancellationToken) =>
            outbox.EnqueueAsync(new AccountMail(
                subscription.CompanyId, MailTemplateCodes.TrialStarted, VariablesOf(subscription), $"TRIAL:{subscription.Id:N}"), cancellationToken);

        private Task<SubscriptionEntity?> FindAsync(Guid id, CancellationToken cancellationToken) =>
            context.Subscriptions.AsNoTracking().Include(s => s.Plan).FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        /// <summary>Bu abonelik açılırken süresi dolmadan kapanan paket; yoksa null (ilk abonelik).</summary>
        private Task<string?> FindPreviousPlanNameAsync(SubscriptionEntity current, CancellationToken cancellationToken)
        {
            var changedAfter = current.CreatedDate - SameChangeWindow;
            return context.Subscriptions.AsNoTracking()
                .Where(s => s.CompanyId == current.CompanyId && s.Id != current.Id && !s.IsActive
                    && s.UpdatedDate >= changedAfter && s.EndDate > current.StartDate)
                .OrderByDescending(s => s.EndDate)
                .Select(s => s.Plan!.Name)
                .FirstOrDefaultAsync(cancellationToken)!;
        }

        private static Dictionary<string, string> VariablesOf(SubscriptionEntity subscription) => new()
        {
            [MailVariables.PlanName] = subscription.Plan?.Name ?? "BGZHUB",
            [MailVariables.StartDate] = DateText(subscription.StartDate),
            [MailVariables.EndDate] = DateText(subscription.EndDate)
        };

        private static string DateText(DateTime date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        private static string DateKey(DateTime date) => date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        private async Task GuardAsync(Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Abonelik maili hazırlanamadı.");
            }
        }
    }
}
