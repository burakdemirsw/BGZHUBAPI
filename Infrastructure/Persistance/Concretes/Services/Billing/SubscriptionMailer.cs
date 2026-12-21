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
using SubscriptionPaymentEntity = Domain.Entities.SubscriptionPayment;

namespace Persistance.Concretes.Services.Billing
{
    /// <inheritdoc />
    internal sealed class SubscriptionMailer(AIMessageDbContext context, IMailOutbox outbox, ILogger<SubscriptionMailer> logger) : ISubscriptionMailer
    {
        /// <summary>Servis açıldığında eskiden başlamış / bitmiş aboneliklere mail gitmesin diye geriye bakılan süre.</summary>
        private static readonly TimeSpan RecentWindow = TimeSpan.FromDays(2);

        /// <summary>Başka lisansa geçince eski satır, yenisiyle aynı anda kapatılır.</summary>
        private static readonly TimeSpan SameChangeWindow = TimeSpan.FromMinutes(1);
        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        /// <inheritdoc />
        public Task PlansAppliedAsync(IReadOnlyCollection<Guid> subscriptionIds, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            var subscriptions = await context.Subscriptions.AsNoTracking()
                .Include(s => s.Plan)
                .Where(s => subscriptionIds.Contains(s.Id))
                .OrderBy(s => s.Plan!.SortOrder)
                .ToListAsync(cancellationToken);

            var applied = new List<(string Code, string? PreviousPlanName, SubscriptionEntity Subscription)>();
            foreach (var subscription in subscriptions)
            {
                if (IsTrial(subscription))
                    await EnqueueTrialStartedAsync(subscription, cancellationToken);
                else if (subscription.UpdatedDate > subscription.CreatedDate)
                    applied.Add((MailTemplateCodes.SubscriptionRenewed, null, subscription)); // satır yeni açılmadı, süresi uzadı
                else if (await FindPreviousPlanNamesAsync(subscription, cancellationToken) is { } previous)
                    applied.Add((MailTemplateCodes.SubscriptionChanged, previous, subscription));
                else
                    applied.Add((MailTemplateCodes.SubscriptionStarted, null, subscription));
            }

            // Birlikte alınan lisanslar tek mailde yazılır
            foreach (var group in applied.GroupBy(a => (a.Code, a.PreviousPlanName, a.Subscription.EndDate.Date)))
            {
                var variables = VariablesOf(group.Select(a => a.Subscription).ToList());
                if (group.Key.PreviousPlanName is { } previous)
                    variables[MailVariables.PreviousPlanName] = previous;
                await outbox.EnqueueAsync(new AccountMail(group.First().Subscription.CompanyId, group.Key.Code, variables), cancellationToken);
            }
        });

        /// <inheritdoc />
        public Task CancelledAsync(Guid subscriptionId, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            if (await FindAsync(subscriptionId, cancellationToken) is not { } subscription)
                return;
            var variables = VariablesOf([subscription]);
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
                [MailVariables.PaymentDescription] = DescriptionOf(payment),
                [MailVariables.PaymentAmount] = AmountText(payment),
                [MailVariables.PaymentMethod] = payment.PaymentMethod ?? "—",
                [MailVariables.PaymentDate] = DateText(payment.PaymentDate)
            }, $"PAYMENT:{payment.Id:N}"), cancellationToken);
        });

        /// <inheritdoc />
        public Task PaymentFailedAsync(Guid paymentId, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            var payment = await context.SubscriptionPayments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);
            if (payment is null)
                return;
            await outbox.EnqueueAsync(new AccountMail(payment.CompanyId, MailTemplateCodes.PaymentFailed, new Dictionary<string, string>
            {
                [MailVariables.PaymentDescription] = DescriptionOf(payment),
                [MailVariables.PaymentAmount] = AmountText(payment),
                [MailVariables.FailureReason] = payment.ErrorMessage ?? string.Empty
            }, $"PAYMENT_FAILED:{DateKey(DateTime.Now)}"), cancellationToken);
        });

        /// <inheritdoc />
        public Task BankTransferRejectedAsync(Guid paymentId, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            var payment = await context.SubscriptionPayments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);
            if (payment is null)
                return;
            await outbox.EnqueueAsync(new AccountMail(payment.CompanyId, MailTemplateCodes.BankTransferRejected, new Dictionary<string, string>
            {
                [MailVariables.PaymentDescription] = DescriptionOf(payment),
                [MailVariables.PaymentAmount] = AmountText(payment),
                [MailVariables.FailureReason] = payment.ErrorMessage ?? string.Empty
            }, $"BANK_TRANSFER_REJECTED:{payment.Id:N}"), cancellationToken);
        });

        /// <inheritdoc />
        public async Task<bool> AutoRenewNoticeAsync(
            Guid subscriptionId, DateTime chargeDate, decimal approxAmount, string cardLast4, CancellationToken cancellationToken = default)
        {
            var written = 0;
            await GuardAsync(async () =>
            {
                if (await FindAsync(subscriptionId, cancellationToken) is not { } subscription)
                    return;
                var variables = VariablesOf([subscription]);
                variables[MailVariables.ChargeDate] = DateText(chargeDate);
                variables[MailVariables.PaymentAmount] = $"{approxAmount.ToString("N2", Turkish)} TL";
                variables[MailVariables.CardLast4] = cardLast4;
                written = await outbox.EnqueueAsync(new AccountMail(subscription.CompanyId, MailTemplateCodes.AutoRenewNotice, variables,
                    $"AUTO_RENEW_NOTICE:{subscription.Id:N}:{DateKey(subscription.EndDate)}"), cancellationToken);
            });
            return written > 0;
        }

        /// <inheritdoc />
        public Task AutoRenewFailedAsync(Guid paymentId, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            var payment = await context.SubscriptionPayments.AsNoTracking().Include(p => p.Subscription)
                .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);
            if (payment?.Subscription is not { } subscription)
                return;
            await outbox.EnqueueAsync(new AccountMail(payment.CompanyId, MailTemplateCodes.AutoRenewFailed, new Dictionary<string, string>
            {
                [MailVariables.PaymentDescription] = DescriptionOf(payment),
                [MailVariables.PaymentAmount] = AmountText(payment),
                [MailVariables.FailureReason] = payment.ErrorMessage ?? string.Empty,
                [MailVariables.EndDate] = DateText(subscription.EndDate)
            }, $"AUTO_RENEW_FAILED:{payment.Id:N}"), cancellationToken);
        });

        /// <inheritdoc />
        public Task AutoRenewStoppedAsync(Guid subscriptionId, string reason, CancellationToken cancellationToken = default) => GuardAsync(async () =>
        {
            if (await FindAsync(subscriptionId, cancellationToken) is not { } subscription)
                return;
            var variables = VariablesOf([subscription]);
            variables[MailVariables.FailureReason] = reason;
            await outbox.EnqueueAsync(new AccountMail(subscription.CompanyId, MailTemplateCodes.AutoRenewStopped, variables,
                $"AUTO_RENEW_STOPPED:{subscription.Id:N}:{DateKey(subscription.EndDate)}"), cancellationToken);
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
            var licensedCompanies = rows.Where(s => !IsTrial(s) && s.EndDate > now).Select(s => s.CompanyId).ToHashSet();
            var autoRenewing = await AutoRenewingAsync(rows, cancellationToken);
            // Lisans almış müşteriye denemenin bitişi yazılmaz; aynı gün biten lisanslar tek mailde toplanır
            var groups = rows
                .Where(s => !IsTrial(s) || !licensedCompanies.Contains(s.CompanyId))
                .GroupBy(s => (s.CompanyId, IsTrial: IsTrial(s), s.EndDate.Date))
                .Select(g => g.OrderBy(s => s.StartDate).ThenBy(s => s.Id).ToList());
            foreach (var group in groups)
            {
                var first = group[0];
                if (group.Max(s => s.EndDate) <= now)
                {
                    written += await outbox.EnqueueAsync(new AccountMail(
                        first.CompanyId, MailTemplateCodes.SubscriptionExpired, VariablesOf(group),
                        $"EXPIRED:{first.Id:N}:{DateKey(first.EndDate)}"), cancellationToken);
                    continue;
                }

                if (IsTrial(first) && first.StartDate > recent)
                    written += await EnqueueTrialStartedAsync(first, cancellationToken);
                // Kayıtlı karttan yenilenecek lisansa "süreniz doluyor" yazılmaz; çekimi otomatik yenileme maili haber verir
                var expiring = group.Where(s => !autoRenewing.Contains(s.Id)).ToList();
                if (expiring.Count > 0)
                    written += await EnqueueExpiringAsync(expiring, reminderDays, now, cancellationToken);
            }
            return written;
        }

        private async Task<int> EnqueueExpiringAsync(
            List<SubscriptionEntity> group, IReadOnlyCollection<int> reminderDays, DateTime now, CancellationToken cancellationToken)
        {
            var subscription = group[0];
            var daysLeft = (int)Math.Ceiling((subscription.EndDate - now).TotalDays);
            // 7 günlük denemeye başladığı gün "7 gün kaldı" yazılmaz
            var totalDays = (subscription.EndDate - subscription.StartDate).TotalDays;
            var reminder = reminderDays.Where(day => daysLeft <= day && day < totalDays).DefaultIfEmpty(0).Min();
            if (reminder == 0)
                return 0;

            var variables = VariablesOf(group);
            variables[MailVariables.DaysLeft] = daysLeft.ToString(CultureInfo.InvariantCulture);
            var code = IsTrial(subscription) ? MailTemplateCodes.TrialExpiring : MailTemplateCodes.SubscriptionExpiring;
            return await outbox.EnqueueAsync(new AccountMail(
                subscription.CompanyId, code, variables, $"EXPIRING:{subscription.Id:N}:{DateKey(subscription.EndDate)}:{reminder}"), cancellationToken);
        }

        /// <summary>
        /// Otomatik yenilenecek lisanslar: yenilemesi açık, şirketin kayıtlı kartı var ve kart saklama Kartla Ödeme'de açık. Kart
        /// saklama kapatılırsa hatırlatmalar yeniden gider (karttan çekilmeyecektir).
        /// </summary>
        private async Task<HashSet<Guid>> AutoRenewingAsync(List<SubscriptionEntity> rows, CancellationToken cancellationToken)
        {
            var candidates = rows.Where(s => s.IsAutoRenew).ToList();
            if (candidates.Count == 0
                || !await context.PayTrSettings.AnyAsync(s => s.IsActive && s.IsAutoRenewEnabled, cancellationToken))
                return [];
            var companyIds = candidates.Select(s => s.CompanyId).Distinct().ToList();
            var withCard = (await context.SubscriptionCards
                .Where(c => c.IsActive && companyIds.Contains(c.CompanyId))
                .Select(c => c.CompanyId)
                .ToListAsync(cancellationToken)).ToHashSet();
            return candidates.Where(s => withCard.Contains(s.CompanyId)).Select(s => s.Id).ToHashSet();
        }

        private Task<int> EnqueueTrialStartedAsync(SubscriptionEntity subscription, CancellationToken cancellationToken) =>
            outbox.EnqueueAsync(new AccountMail(
                subscription.CompanyId, MailTemplateCodes.TrialStarted, VariablesOf([subscription]), TrialDedupKey(subscription.Id)), cancellationToken);

        /// <summary>Denemenin başladığı haberi; yeni üyede bu haberi "hoş geldiniz" maili verir.</summary>
        internal static string TrialDedupKey(Guid subscriptionId) => $"TRIAL:{subscriptionId:N}";

        private Task<SubscriptionEntity?> FindAsync(Guid id, CancellationToken cancellationToken) =>
            context.Subscriptions.AsNoTracking().Include(s => s.Plan).FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        /// <summary>Bu lisans açılırken süresi dolmadan kapanan ücretli lisanslar; yoksa null.</summary>
        private async Task<string?> FindPreviousPlanNamesAsync(SubscriptionEntity current, CancellationToken cancellationToken)
        {
            var changedAfter = current.CreatedDate - SameChangeWindow;
            var names = await context.Subscriptions.AsNoTracking()
                .Where(s => s.CompanyId == current.CompanyId && s.Id != current.Id && !s.IsActive && !s.IsCancelled
                    && s.BillingPeriod != SubscriptionBillingPeriods.Trial
                    && s.UpdatedDate >= changedAfter && s.EndDate > current.StartDate)
                .OrderBy(s => s.Plan!.SortOrder)
                .Select(s => s.Plan!.Name)
                .ToListAsync(cancellationToken);
            return names.Count == 0 ? null : string.Join(", ", names.Distinct());
        }

        private static bool IsTrial(SubscriptionEntity subscription) => subscription.BillingPeriod == SubscriptionBillingPeriods.Trial;

        /// <summary>Lisans adları virgülle birleşir; tarihler ilk lisansındır (birlikte verilenler aynı gün biter).</summary>
        private static Dictionary<string, string> VariablesOf(IReadOnlyList<SubscriptionEntity> subscriptions) => new()
        {
            [MailVariables.PlanName] = string.Join(", ", subscriptions.Select(s => s.Plan?.Name ?? "BGZHUB")),
            [MailVariables.StartDate] = DateText(subscriptions[0].StartDate),
            [MailVariables.EndDate] = DateText(subscriptions[0].EndDate)
        };

        /// <summary>Ödemenin açıklaması; hediye çeki kullanıldıysa kodu da yazılır (tutar indirimli tutardır).</summary>
        private static string DescriptionOf(SubscriptionPaymentEntity payment)
        {
            var description = payment.Description ?? "BGZHUB aboneliği";
            return string.IsNullOrEmpty(payment.VoucherCode) ? description : $"{description} · Hediye çeki {payment.VoucherCode}";
        }

        private static string AmountText(SubscriptionPaymentEntity payment) =>
            $"{payment.Amount.ToString("N2", Turkish)} {(payment.Currency == "TRY" ? "TL" : payment.Currency)}";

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
