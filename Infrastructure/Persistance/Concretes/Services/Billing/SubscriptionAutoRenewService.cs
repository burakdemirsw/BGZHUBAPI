#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.DTOs.Billing;
using Application.DTOs.RoleUser;
using Application.Services;
using Application.Services.BackgroundJobs;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistance.Context;
using SubscriptionEntity = Domain.Entities.Subscription;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>Lisansın otomatik yenilenip yenilenemeyeceği: aylık / yıllık dönemli ve bugün kartla satılan lisans.</summary>
    internal static class SubscriptionAutoRenewRules
    {
        public static bool CanAutoRenew(SubscriptionEntity subscription) =>
            SubscriptionBillingPeriods.IsPayable(subscription.BillingPeriod)
            && subscription.Plan is { IsActive: true, IsTrial: false, IsCustomPrice: false } plan
            && SubscriptionLifecycleService.PriceOf(plan, subscription.BillingPeriod) > 0;
    }

    /// <summary>
    /// Otomatik yenileme. Bitişten ChargeDaysBefore gün önce kayıtlı karttan çekilir (ondan NoticeDays gün önce mail gider);
    /// reddedilirse bitişe kadar günde bir yeniden denenir. MaxAttempts denemede alınamazsa, kart yoksa ya da lisans artık
    /// satılmıyorsa otomatik yenileme kapanır ve müşteriye yazılır; lisans bitişinde biter. Çekim ve tamamlama ödeme servisindedir
    /// (ISubscriptionCheckoutService.ChargeRenewalAsync), başarılı yenileme kartla ödemedeki gibi lisansı uzatır.
    /// </summary>
    public sealed class SubscriptionAutoRenewService(
        AIMessageDbContext context,
        ISubscriptionCheckoutService checkout,
        ISubscriptionCardService cards,
        IPayTrSettingsService payTrSettings,
        IRoleUserService roleUserService,
        ISubscriptionMailer mailer,
        ILogger<SubscriptionAutoRenewService> logger) : ISubscriptionAutoRenewService
    {
        /// <summary>Reddedilen çekimden sonra yeniden denemeden önce beklenen süre (iş saatlik çalışır: günde bir deneme).</summary>
        private static readonly TimeSpan RetrySpacing = TimeSpan.FromHours(20);

        /// <summary>Sonucu bildirimle gelmeyen çekim bu süreden sonra PayTR'ye sorulur.</summary>
        private static readonly TimeSpan SettleAfter = TimeSpan.FromMinutes(15);

        /// <summary>Bu süre sonunda da sonucu bilinmeyen çekim başarısız sayılır (geç gelen başarılı bildirim yine tamamlar).</summary>
        private static readonly TimeSpan GiveUpAfter = TimeSpan.FromHours(6);

        /// <summary>Bitişi geçtiği hâlde yenilemesi açık kalan lisans bu süre içinde kapatılır (son deneme bitişe yetişmediyse).</summary>
        private static readonly TimeSpan ExpiredWindow = TimeSpan.FromDays(3);

        private const string NoCardReason = "Kayıtlı kartınız yok ya da kartınız artık kullanılamıyor.";
        private const string NotPaidReason = "Lisansın bitişine kadar kartınızdan ödeme alınamadı.";

        /// <inheritdoc />
        public async Task SetAsync(Guid userId, Guid subscriptionId, bool isEnabled, CancellationToken cancellationToken = default)
        {
            var companyId = await SubscriptionCardService.RequireManagerCompanyAsync(roleUserService, context, userId, cancellationToken);
            var subscription = await context.Subscriptions
                .Include(s => s.Plan)
                .FirstOrDefaultAsync(s => s.Id == subscriptionId && s.CompanyId == companyId && s.IsActive && !s.IsCancelled, cancellationToken)
                ?? throw AppErrors.SubscriptionNotFound;

            if (isEnabled)
            {
                var isSystemAdmin = await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
                if (!(await payTrSettings.GetAsync(cancellationToken)).IsAutoRenewOpenFor(isSystemAdmin))
                    throw AppErrors.AutoRenewNotAvailable;
                if (!SubscriptionAutoRenewRules.CanAutoRenew(subscription))
                    throw AppErrors.AutoRenewNotPossible;
                if (await cards.GetKeysAsync(companyId, cancellationToken) is null)
                    throw AppErrors.SavedCardRequired;
            }

            subscription.IsAutoRenew = isEnabled;
            await context.SaveChangesAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task<int> RunAsync(SubscriptionAutoRenewOptions options, CancellationToken cancellationToken = default)
        {
            var setting = await payTrSettings.GetAsync(cancellationToken);
            if (!setting.IsActive || !setting.IsAutoRenewEnabled)
                return 0;

            var now = DateTime.Now;
            var handled = 0;
            var pending = await context.SubscriptionPayments.AsNoTracking()
                .Where(p => p.PaymentMethod == SubscriptionPaymentMethods.AutoRenewal
                    && p.Status == SubscriptionPaymentStatuses.Pending
                    && p.CreatedDate < now - SettleAfter)
                .Select(p => new { p.Id, p.CreatedDate })
                .ToListAsync(cancellationToken);
            foreach (var payment in pending)
            {
                await checkout.SettleRenewalAsync(payment.Id, payment.CreatedDate < now - GiveUpAfter, cancellationToken);
                handled++;
            }

            var chargeDays = Math.Max(1, options.ChargeDaysBefore);
            var noticeDays = Math.Max(0, options.NoticeDays);
            var maxAttempts = Math.Max(1, options.MaxAttempts);
            var horizon = now.AddDays(chargeDays + noticeDays);
            var since = now - ExpiredWindow;
            var rows = await context.Subscriptions.AsNoTracking()
                .Where(s => s.IsAutoRenew && s.IsActive && !s.IsCancelled && s.EndDate > since && s.EndDate <= horizon && !s.Company!.IsBlocked)
                .OrderBy(s => s.EndDate)
                .Select(s => new { s.Id, s.CompanyId, s.EndDate })
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                try
                {
                    if (await ProcessAsync(row.Id, row.CompanyId, row.EndDate, now, chargeDays, maxAttempts, cancellationToken))
                        handled++;
                }
                catch (AppException ex)
                {
                    // Lisans artık satılmıyor, başka lisansın içinde kaldı ya da kart yok: yenilenemez
                    await StopAsync(row.Id, ex.Message, cancellationToken);
                    handled++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Otomatik yenileme işlenemedi: abonelik {SubscriptionId}", row.Id);
                }
            }
            return handled;
        }

        /// <summary>Lisansın bu çalışmadaki işi: haber, çekim, yeniden deneme ya da kapatma. Bir şey yapıldıysa true.</summary>
        private async Task<bool> ProcessAsync(
            Guid subscriptionId, Guid companyId, DateTime endDate, DateTime now, int chargeDays, int maxAttempts, CancellationToken cancellationToken)
        {
            if (await cards.GetKeysAsync(companyId, cancellationToken) is not { } card)
            {
                await StopAsync(subscriptionId, NoCardReason, cancellationToken);
                return true;
            }

            var chargeFrom = endDate.AddDays(-chargeDays);
            if (now < chargeFrom)
            {
                var quote = await checkout.QuoteRenewalAsync(subscriptionId, cancellationToken);
                return await mailer.AutoRenewNoticeAsync(subscriptionId, chargeFrom, quote.TotalAmount, card.Last4, cancellationToken);
            }

            // Bu dönemin denemeleri (önceki dönemin ödemesi bir dönem öncedir)
            var attempts = await context.SubscriptionPayments.AsNoTracking()
                .Where(p => p.SubscriptionId == subscriptionId
                    && p.PaymentMethod == SubscriptionPaymentMethods.AutoRenewal
                    && p.CreatedDate >= chargeFrom.AddDays(-1))
                .OrderBy(p => p.CreatedDate)
                .Select(p => new { p.Id, p.Status, p.CreatedDate, p.ErrorMessage })
                .ToListAsync(cancellationToken);
            if (attempts.Any(a => a.Status != SubscriptionPaymentStatuses.Failed))
                return false; // sonucu beklenen ya da alınmış ödeme var

            var lastFailed = attempts.LastOrDefault();
            if (attempts.Count >= maxAttempts || endDate <= now)
            {
                await StopAsync(subscriptionId, NotPaidText(lastFailed?.ErrorMessage), cancellationToken);
                return true;
            }
            if (lastFailed is not null)
            {
                // Bildirimle gelen ret de burada yazılır; her ret bir kez
                await mailer.AutoRenewFailedAsync(lastFailed.Id, cancellationToken);
                if (lastFailed.CreatedDate > now - RetrySpacing)
                    return false;
            }

            var result = await checkout.ChargeRenewalAsync(subscriptionId, cancellationToken);
            logger.LogInformation("Otomatik yenileme denendi: abonelik {SubscriptionId}, sonuç {Status}", subscriptionId, result.Status);
            if (result.Status == PayTrChargeStatuses.Failed)
            {
                if (attempts.Count + 1 >= maxAttempts)
                    await StopAsync(subscriptionId, NotPaidText(result.Reason), cancellationToken);
                else
                    await mailer.AutoRenewFailedAsync(result.PaymentId, cancellationToken);
            }
            return true;
        }

        private async Task StopAsync(Guid subscriptionId, string reason, CancellationToken cancellationToken)
        {
            var stopped = await context.Subscriptions
                .Where(s => s.Id == subscriptionId && s.IsAutoRenew)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsAutoRenew, false), cancellationToken);
            if (stopped == 0)
                return;
            logger.LogInformation("Otomatik yenileme kapandı: abonelik {SubscriptionId}, {Reason}", subscriptionId, reason);
            await mailer.AutoRenewStoppedAsync(subscriptionId, reason, cancellationToken);
        }

        private static string NotPaidText(string? lastReason) =>
            string.IsNullOrWhiteSpace(lastReason) ? NotPaidReason : $"{NotPaidReason} Son neden: {lastReason.Trim()}";
    }

    /// <summary>Lisansların otomatik yenilenmesi (dbo.BackgroundJobs: SUBSCRIPTION_AUTO_RENEW).</summary>
    internal sealed class SubscriptionAutoRenewJob(
        ISubscriptionAutoRenewService service, IBackgroundJobService backgroundJobService, IOptions<SubscriptionAutoRenewOptions> options) : IScheduledJob
    {
        private const int LockSeconds = 30 * 60;
        private readonly SubscriptionAutoRenewOptions _defaults = options.Value;

        public BackgroundJobDefinition Definition => new(
            BackgroundJobCodes.SubscriptionAutoRenew,
            "Lisans otomatik yenileme",
            "Otomatik yenilemesi açık lisansları bitişinden önce şirketin kayıtlı kartından yeniler: önceden mail yazar, çekilemezse günde bir yeniden dener, olmazsa yenilemeyi kapatır. Lisanslar > Kartla Ödeme'de kart saklama kapalıyken bir şey yapmaz.",
            _defaults.Enabled,
            _defaults.PollSeconds,
            null,
            LockSeconds,
            [
                BackgroundJobSettingSeed.Int(nameof(SubscriptionAutoRenewOptions.NoticeDays), "Haber günü",
                    "İlk çekimden kaç gün önce \"kartınızdan çekilecek\" maili gider (0: gitmez).", _defaults.NoticeDays, 0, 14),
                BackgroundJobSettingSeed.Int(nameof(SubscriptionAutoRenewOptions.ChargeDaysBefore), "Çekim günü",
                    "Lisansın bitişine kaç gün kala ilk kez çekilir; reddedilirse bitişe kadar günde bir yeniden denenir.", _defaults.ChargeDaysBefore, 1, 7),
                BackgroundJobSettingSeed.Int(nameof(SubscriptionAutoRenewOptions.MaxAttempts), "Deneme sayısı",
                    "Bir dönemde en çok kaç kez denenir; hepsi reddedilirse otomatik yenileme kapanır.", _defaults.MaxAttempts, 1, 5)
            ]);

        public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        {
            var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.SubscriptionAutoRenew, _defaults, cancellationToken);
            return await service.RunAsync(settings, cancellationToken);
        }
    }
}
