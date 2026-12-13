#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistance.Context;
using SubscriptionEntity = Domain.Entities.Subscription;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>
    /// Cüzdanın dönemi (paketin aylık kredisi) her okumada geçerli abonelikle karşılaştırılır; paket atama, uzatma ve iptal
    /// cüzdana ayrıca haber vermez. Aynı anda gelen istekler bakiyeyi bozmasın diye yazmalar tek UPDATE ile yapılır.
    /// </summary>
    public sealed class AiCreditService(
        AIMessageDbContext context,
        IAiCreditSettingsService settingsService,
        IServiceScopeFactory scopeFactory,
        IOptions<BillingOptions> billingOptions,
        ILogger<AiCreditService> logger) : IAiCreditService
    {
        private const int MaxNoteLength = 300;

        /// <inheritdoc />
        public async Task<bool> HasCreditAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            try
            {
                var setting = await settingsService.GetAsync(cancellationToken);
                var wallet = await GetCurrentWalletAsync(companyId, createAlways: false, cancellationToken);
                return wallet is null ? setting.AllowWithoutPlan : !AiCreditCalculator.StatusOf(wallet, setting).IsExhausted;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "AI kredisi okunamadı, AI durdurulmadı. CompanyId={CompanyId}", companyId);
                return true;
            }
        }

        /// <inheritdoc />
        public async Task EnsureCreditAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            if (!await HasCreditAsync(companyId, cancellationToken))
                throw AppErrors.AiCreditExhausted;
        }

        /// <inheritdoc />
        public async Task<AiCreditStatus?> GetStatusAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var wallet = await GetCurrentWalletAsync(companyId, createAlways: false, cancellationToken);
            return wallet is null ? null : AiCreditCalculator.StatusOf(wallet, await settingsService.GetAsync(cancellationToken));
        }

        /// <inheritdoc />
        public async Task<IReadOnlyDictionary<Guid, AiCreditStatus>> GetStatusesAsync(
            IReadOnlyCollection<Guid> companyIds, CancellationToken cancellationToken = default)
        {
            var now = DateTime.Now;
            var subscriptions = (await CurrentSubscriptions(now).Where(s => companyIds.Contains(s.CompanyId)).ToListAsync(cancellationToken))
                .GroupBy(s => s.CompanyId)
                .ToDictionary(g => g.Key, g => g.First());
            var wallets = await context.AiCreditWallets.AsNoTracking()
                .Where(w => companyIds.Contains(w.CompanyId))
                .ToDictionaryAsync(w => w.CompanyId, cancellationToken);

            var setting = await settingsService.GetAsync(cancellationToken);
            var result = new Dictionary<Guid, AiCreditStatus>();
            foreach (var companyId in companyIds.Distinct())
            {
                var subscription = subscriptions.GetValueOrDefault(companyId);
                var wallet = wallets.GetValueOrDefault(companyId);
                if (wallet is null && subscription is null)
                    continue;
                if (!IsCurrent(wallet, subscription, now))
                    wallet = await RenewPeriodAsync(companyId, subscription, now, cancellationToken);
                result[companyId] = AiCreditCalculator.StatusOf(wallet!, setting);
            }
            return result;
        }

        /// <inheritdoc />
        public async Task ChargeAsync(Guid companyId, decimal costUsd, CancellationToken cancellationToken = default)
        {
            if (costUsd <= 0)
                return;

            // Yüklenen krediden yalnız bu isteğin aylık krediyi aşan kısmı düşer; sağ taraftaki değerler UPDATE öncesinindir
            var changed = await context.AiCreditWallets
                .Where(w => w.CompanyId == companyId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.LoadedUsd, w =>
                        w.PeriodAllowanceUsd == null || w.PeriodUsedUsd + costUsd <= w.PeriodAllowanceUsd ? w.LoadedUsd
                        : w.PeriodUsedUsd >= w.PeriodAllowanceUsd ? w.LoadedUsd - costUsd
                        : w.LoadedUsd - (w.PeriodUsedUsd + costUsd - w.PeriodAllowanceUsd.Value))
                    .SetProperty(w => w.PeriodUsedUsd, w => w.PeriodUsedUsd + costUsd)
                    .SetProperty(w => w.UpdatedDate, DateTime.Now), cancellationToken);
            if (changed > 0)
                await AlertIfNeededAsync(companyId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task AddAsync(AiCreditEntry entry, CancellationToken cancellationToken = default)
        {
            await GetCurrentWalletAsync(entry.CompanyId, createAlways: true, cancellationToken);

            var now = DateTime.Now;
            var isLoad = entry.CreditUsd > 0;
            await context.AiCreditWallets
                .Where(w => w.CompanyId == entry.CompanyId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.LoadedUsd, w => w.LoadedUsd + entry.CreditUsd)
                    .SetProperty(w => w.LastLoadUsd, w => isLoad ? entry.CreditUsd : w.LastLoadUsd)
                    .SetProperty(w => w.AlertLevel, w => isLoad ? AiCreditAlertLevels.None : w.AlertLevel)
                    .SetProperty(w => w.UpdatedDate, now), cancellationToken);

            var note = entry.Note?.Trim();
            context.AiCreditTransactions.Add(new AiCreditTransaction
            {
                Id = Guid.NewGuid(),
                CompanyId = entry.CompanyId,
                TypeCode = entry.TypeCode,
                CreditUsd = entry.CreditUsd,
                PaymentId = entry.PaymentId,
                Note = string.IsNullOrEmpty(note) ? null : note.Length > MaxNoteLength ? note[..MaxNoteLength] : note,
                UserId = entry.UserId,
                CreatedDate = now
            });
            await context.SaveChangesAsync(cancellationToken);
        }

        /// <summary>
        /// Geçerli dönemdeki cüzdan. Hiç aboneliği olmamış ve kredi yüklenmemiş şirketin cüzdanı yoktur (null); createAlways
        /// kredi yüklenirken cüzdanı yine de açar.
        /// </summary>
        private async Task<AiCreditWallet?> GetCurrentWalletAsync(Guid companyId, bool createAlways, CancellationToken cancellationToken)
        {
            var now = DateTime.Now;
            var subscription = await CurrentSubscriptions(now).FirstOrDefaultAsync(s => s.CompanyId == companyId, cancellationToken);
            var wallet = await FindWalletAsync(companyId, cancellationToken);
            if (IsCurrent(wallet, subscription, now))
                return wallet;

            if (wallet is null && subscription is null && !createAlways
                && !await context.Subscriptions.AnyAsync(s => s.CompanyId == companyId, cancellationToken))
                return null;

            return await RenewPeriodAsync(companyId, subscription, now, cancellationToken);
        }

        /// <summary>Geçerli abonelikler, sonu en ileride olan önce. Bitenler ek süre boyunca sayılır: kalan kredi hemen kesilmez.</summary>
        private IQueryable<SubscriptionEntity> CurrentSubscriptions(DateTime now)
        {
            var graceStart = now.AddDays(-billingOptions.Value.GraceDays);
            return context.Subscriptions.AsNoTracking()
                .Include(s => s.Plan)
                .Where(s => s.IsActive && !s.IsCancelled && s.StartDate <= now && s.EndDate > graceStart)
                .OrderByDescending(s => s.EndDate);
        }

        private static bool IsCurrent(AiCreditWallet? wallet, SubscriptionEntity? subscription, DateTime now) =>
            wallet is not null
            && wallet.PeriodSubscriptionId == subscription?.Id
            && wallet.PeriodStart == (subscription is null ? null : AiCreditCalculator.PeriodOf(subscription, now).Start);

        private async Task<AiCreditWallet?> RenewPeriodAsync(
            Guid companyId, SubscriptionEntity? subscription, DateTime now, CancellationToken cancellationToken)
        {
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.AiCreditWallets (CompanyId, LoadedUsd, LastLoadUsd, PeriodAllowanceUsd, PeriodUsedUsd, AlertLevel, UpdatedDate)
                SELECT {companyId}, 0, 0, 0, 0, 0, {now}
                WHERE NOT EXISTS (SELECT 1 FROM dbo.AiCreditWallets WITH (UPDLOCK, HOLDLOCK) WHERE CompanyId = {companyId})
                """, cancellationToken);

            // Aynı anda iki istek dönemi yenilemeye çalışırsa ikincisi koşula uymaz; arada harcanan tutar sıfırlanmaz
            var subscriptionId = subscription?.Id;
            (DateTime Start, DateTime End)? period = subscription is null ? null : AiCreditCalculator.PeriodOf(subscription, now);
            var periodStart = period?.Start;
            var periodEnd = period?.End;
            var allowance = AiCreditCalculator.AllowanceOf(subscription?.Plan);
            await context.AiCreditWallets
                .Where(w => w.CompanyId == companyId && (w.PeriodSubscriptionId != subscriptionId || w.PeriodStart != periodStart))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.PeriodSubscriptionId, subscriptionId)
                    .SetProperty(w => w.PeriodStart, periodStart)
                    .SetProperty(w => w.PeriodEnd, periodEnd)
                    .SetProperty(w => w.PeriodAllowanceUsd, allowance)
                    .SetProperty(w => w.PeriodUsedUsd, 0m)
                    .SetProperty(w => w.AlertLevel, AiCreditAlertLevels.None)
                    .SetProperty(w => w.UpdatedDate, now), cancellationToken);
            return await FindWalletAsync(companyId, cancellationToken);
        }

        private Task<AiCreditWallet?> FindWalletAsync(Guid companyId, CancellationToken cancellationToken) =>
            context.AiCreditWallets.AsNoTracking().FirstOrDefaultAsync(w => w.CompanyId == companyId, cancellationToken);

        private async Task AlertIfNeededAsync(Guid companyId, CancellationToken cancellationToken)
        {
            if (await FindWalletAsync(companyId, cancellationToken) is not { } wallet)
                return;

            var status = AiCreditCalculator.StatusOf(wallet, await settingsService.GetAsync(cancellationToken));
            var level = status.IsExhausted ? AiCreditAlertLevels.Exhausted : status.IsLow ? AiCreditAlertLevels.Low : AiCreditAlertLevels.None;
            if (level <= wallet.AlertLevel)
                return;

            // Haberi seviyeyi yükselten ilk istek verir
            var claimed = await context.AiCreditWallets
                .Where(w => w.CompanyId == companyId && w.AlertLevel < level)
                .ExecuteUpdateAsync(s => s.SetProperty(w => w.AlertLevel, level), cancellationToken);
            if (claimed > 0)
                NotifyInBackground(companyId, level, status);
        }

        /// <summary>E-posta saniyeler sürebilir; AI cevabı onu beklemez.</summary>
        private void NotifyInBackground(Guid companyId, byte level, AiCreditStatus status) => _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IAiCreditNotifier>().NotifyAsync(companyId, level, status);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "AI kredisi uyarısı gönderilemedi. CompanyId={CompanyId}", companyId);
            }
        });
    }
}
