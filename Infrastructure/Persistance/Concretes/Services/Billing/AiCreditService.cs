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
    /// Cüzdanın dönemi ve aylık kredisi (geçerli lisansların toplamı) her okumada lisanslarla karşılaştırılır; lisans verme,
    /// uzatma ve iptal cüzdana ayrıca haber vermez. Aynı anda gelen istekler bakiyeyi bozmasın diye yazmalar tek UPDATE ile yapılır.
    /// </summary>
    public sealed class AiCreditService(
        AIMessageDbContext context,
        IAiCreditSettingsService settingsService,
        ISubscriptionServiceGate serviceGate,
        IServiceScopeFactory scopeFactory,
        IOptions<BillingOptions> billingOptions,
        ILogger<AiCreditService> logger) : IAiCreditService
    {
        private const int MaxNoteLength = 300;

        /// <summary>
        /// Şirketin geçerli kredi dönemi. Dönem gününü bir lisans belirler (SubscriptionId); yanına lisans alınınca dönem
        /// değişmez, yalnız aylık kredi artar.
        /// </summary>
        private sealed record CreditPeriod(Guid SubscriptionId, DateTime Start, DateTime End, decimal? AllowanceUsd);

        /// <inheritdoc />
        public async Task<bool> HasCreditAsync(Guid companyId, string appCode, CancellationToken cancellationToken = default) =>
            !await serviceGate.IsStoppedAsync(companyId, appCode, cancellationToken) && await HasBalanceAsync(companyId, cancellationToken);

        private async Task<bool> HasBalanceAsync(Guid companyId, CancellationToken cancellationToken)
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
        public async Task EnsureCreditAsync(Guid companyId, string appCode, CancellationToken cancellationToken = default)
        {
            if (await serviceGate.IsStoppedAsync(companyId, appCode, cancellationToken))
                throw AppErrors.AppNotInPlan;
            if (!await HasBalanceAsync(companyId, cancellationToken))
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
                .ToDictionary(g => g.Key, g => g.ToList());
            var wallets = await context.AiCreditWallets.AsNoTracking()
                .Where(w => companyIds.Contains(w.CompanyId))
                .ToDictionaryAsync(w => w.CompanyId, cancellationToken);

            var setting = await settingsService.GetAsync(cancellationToken);
            var result = new Dictionary<Guid, AiCreditStatus>();
            foreach (var companyId in companyIds.Distinct())
            {
                var wallet = wallets.GetValueOrDefault(companyId);
                var period = PeriodOf(subscriptions.GetValueOrDefault(companyId) ?? [], wallet, now);
                if (wallet is null && period is null)
                    continue;
                if (!IsCurrent(wallet, period))
                    wallet = await SyncPeriodAsync(companyId, wallet, period, now, cancellationToken);
                result[companyId] = AiCreditCalculator.StatusOf(wallet!, setting);
            }
            return result;
        }

        /// <inheritdoc />
        public async Task ChargeAsync(Guid companyId, decimal costUsd, CancellationToken cancellationToken = default)
        {
            if (costUsd <= 0)
                return;

            // Biriken krediden yalnız bu isteğin aylık krediyi aşan kısmı düşer; sağ taraftaki değerler UPDATE öncesinindir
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

        /// <inheritdoc />
        public async Task<AiCreditStatus?> SpendForTestAsync(Guid companyId, bool keepLowBalance, CancellationToken cancellationToken = default)
        {
            var wallet = await GetCurrentWalletAsync(companyId, createAlways: false, cancellationToken);
            if (wallet is null)
                return null;

            var setting = await settingsService.GetAsync(cancellationToken);
            if (wallet.PeriodAllowanceUsd is { } allowance)
            {
                var remaining = Math.Max(0, allowance - wallet.PeriodUsedUsd) + wallet.LoadedUsd;
                // Uyarı sınırının yarısı bırakılır: "azaldı" haberi gider, AI çalışmaya devam eder
                var keep = keepLowBalance ? Math.Round(Math.Max(allowance, wallet.LastLoadUsd) * setting.LowCreditPercent / 100 / 2, 8) : 0;
                if (remaining - keep > 0)
                    await ChargeAsync(companyId, remaining - keep, cancellationToken);
            }
            return await GetStatusAsync(companyId, cancellationToken);
        }

        /// <summary>
        /// Geçerli dönemdeki cüzdan. Hiç aboneliği olmamış ve kredi yüklenmemiş şirketin cüzdanı yoktur (null); createAlways
        /// kredi yüklenirken cüzdanı yine de açar.
        /// </summary>
        private async Task<AiCreditWallet?> GetCurrentWalletAsync(Guid companyId, bool createAlways, CancellationToken cancellationToken)
        {
            var now = DateTime.Now;
            var subscriptions = await CurrentSubscriptions(now).Where(s => s.CompanyId == companyId).ToListAsync(cancellationToken);
            var wallet = await FindWalletAsync(companyId, cancellationToken);
            var period = PeriodOf(subscriptions, wallet, now);
            if (IsCurrent(wallet, period))
                return wallet;

            if (wallet is null && period is null && !createAlways
                && !await context.Subscriptions.AnyAsync(s => s.CompanyId == companyId, cancellationToken))
                return null;

            return await SyncPeriodAsync(companyId, wallet, period, now, cancellationToken);
        }

        /// <summary>Geçerli abonelikler, en eski başlayan önce. Bitenler ek süre boyunca sayılır: kalan kredi hemen kesilmez.</summary>
        private IQueryable<SubscriptionEntity> CurrentSubscriptions(DateTime now) =>
            context.Subscriptions.AsNoTracking()
                .Include(s => s.Plan)
                .WhereCurrent(now, billingOptions.Value.GraceDays)
                .OrderBy(s => s.StartDate).ThenBy(s => s.Id);

        private static CreditPeriod? PeriodOf(IReadOnlyCollection<SubscriptionEntity> subscriptions, AiCreditWallet? wallet, DateTime now)
        {
            if (subscriptions.Count == 0)
                return null;
            var anchor = subscriptions.FirstOrDefault(s => s.Id == wallet?.PeriodSubscriptionId) ?? subscriptions.First();
            var (start, end) = AiCreditCalculator.PeriodOf(anchor, now);
            return new CreditPeriod(anchor.Id, start, end, AiCreditCalculator.AllowanceOf(subscriptions.Select(s => s.Plan!).ToList()));
        }

        private static bool IsSamePeriod(AiCreditWallet wallet, CreditPeriod? period) =>
            wallet.PeriodSubscriptionId == period?.SubscriptionId && wallet.PeriodStart == period?.Start;

        private static bool IsCurrent(AiCreditWallet? wallet, CreditPeriod? period) =>
            wallet is not null && IsSamePeriod(wallet, period) && wallet.PeriodAllowanceUsd == AllowanceOf(period);

        private static decimal? AllowanceOf(CreditPeriod? period) => period is null ? 0 : period.AllowanceUsd;

        private async Task<AiCreditWallet?> SyncPeriodAsync(
            Guid companyId, AiCreditWallet? wallet, CreditPeriod? period, DateTime now, CancellationToken cancellationToken)
        {
            if (wallet is not null && IsSamePeriod(wallet, period))
                await ChangeAllowanceAsync(wallet, AllowanceOf(period), now, cancellationToken);
            else
                await StartPeriodAsync(companyId, period, now, cancellationToken);
            return await FindWalletAsync(companyId, cancellationToken);
        }

        private async Task StartPeriodAsync(Guid companyId, CreditPeriod? period, DateTime now, CancellationToken cancellationToken)
        {
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.AiCreditWallets (CompanyId, LoadedUsd, LastLoadUsd, PeriodAllowanceUsd, PeriodUsedUsd, AlertLevel, UpdatedDate)
                SELECT {companyId}, 0, 0, 0, 0, 0, {now}
                WHERE NOT EXISTS (SELECT 1 FROM dbo.AiCreditWallets WITH (UPDLOCK, HOLDLOCK) WHERE CompanyId = {companyId})
                """, cancellationToken);

            // Aynı anda iki istek dönemi yenilemeye çalışırsa ikincisi koşula uymaz; arada harcanan tutar sıfırlanmaz.
            // Biten dönemin harcanmayan kredisi silinmez, biriken krediye geçer (lisans bitince de); sağ taraf UPDATE öncesinindir.
            var subscriptionId = period?.SubscriptionId;
            var periodStart = period?.Start;
            var periodEnd = period?.End;
            var allowance = AllowanceOf(period);
            await context.AiCreditWallets
                .Where(w => w.CompanyId == companyId && (w.PeriodSubscriptionId != subscriptionId || w.PeriodStart != periodStart))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.LoadedUsd, w =>
                        w.PeriodAllowanceUsd != null && w.PeriodUsedUsd < w.PeriodAllowanceUsd
                            ? w.LoadedUsd + (w.PeriodAllowanceUsd.Value - w.PeriodUsedUsd)
                            : w.LoadedUsd)
                    .SetProperty(w => w.PeriodSubscriptionId, subscriptionId)
                    .SetProperty(w => w.PeriodStart, periodStart)
                    .SetProperty(w => w.PeriodEnd, periodEnd)
                    .SetProperty(w => w.PeriodAllowanceUsd, allowance)
                    .SetProperty(w => w.PeriodUsedUsd, 0m)
                    .SetProperty(w => w.AlertLevel, AiCreditAlertLevels.None)
                    .SetProperty(w => w.UpdatedDate, now), cancellationToken);
        }

        /// <summary>
        /// Dönem içinde lisans eklenince / bitince aylık kredi değişir, harcanan korunur. Eski krediyi aşan harcama biriken
        /// krediden düşülmüştü; yeni krediden yeniden düşülmesin diye eski kredide kesilir. Sınırsızdan dönüşte sıfırdan başlar.
        /// Kredi azalınca (lisans bitti) eski kredinin harcanmamış ama yeni krediye sığmayan kısmı biriken krediye geçer:
        /// kalan kredi lisans bitince silinmez.
        /// </summary>
        private async Task ChangeAllowanceAsync(AiCreditWallet wallet, decimal? allowance, DateTime now, CancellationToken cancellationToken)
        {
            var oldAllowance = wallet.PeriodAllowanceUsd;
            // Sınırsıza geçişte bütün kalan aktarılır; sağ taraftaki değerler UPDATE öncesinindir
            var floor = allowance ?? 0m;
            await context.AiCreditWallets
                .Where(w => w.CompanyId == wallet.CompanyId && w.PeriodStart == wallet.PeriodStart && w.PeriodAllowanceUsd == oldAllowance)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.LoadedUsd, w =>
                        w.PeriodAllowanceUsd == null || w.PeriodUsedUsd >= w.PeriodAllowanceUsd || floor >= w.PeriodAllowanceUsd ? w.LoadedUsd
                        : w.PeriodUsedUsd > floor ? w.LoadedUsd + (w.PeriodAllowanceUsd.Value - w.PeriodUsedUsd)
                        : w.LoadedUsd + (w.PeriodAllowanceUsd.Value - floor))
                    .SetProperty(w => w.PeriodAllowanceUsd, allowance)
                    .SetProperty(w => w.PeriodUsedUsd, w =>
                        w.PeriodAllowanceUsd == null ? 0m
                        : w.PeriodUsedUsd > w.PeriodAllowanceUsd ? w.PeriodAllowanceUsd.Value
                        : w.PeriodUsedUsd)
                    .SetProperty(w => w.AlertLevel, AiCreditAlertLevels.None)
                    .SetProperty(w => w.UpdatedDate, now), cancellationToken);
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
