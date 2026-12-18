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
using Persistance.Context;

namespace Persistance.Concretes.Services.Billing
{
    /// <summary>
    /// Şirketin AI kredisi tek bakiyedir: yüklenen kredi harcandıkça düşer, ay sonunda da lisans bitince de silinmez. Lisansla kredi
    /// gelmez, deneme de kredisiz başlar (kullanıcı kararı, 2026-12-16). Aynı anda gelen istekler bakiyeyi bozmasın diye yazmalar tek
    /// UPDATE ile yapılır.
    /// </summary>
    public sealed class AiCreditService(
        AIMessageDbContext context,
        IAiCreditSettingsService settingsService,
        ISubscriptionServiceGate serviceGate,
        IServiceScopeFactory scopeFactory,
        ILogger<AiCreditService> logger) : IAiCreditService
    {
        private const int MaxNoteLength = 300;

        /// <inheritdoc />
        public async Task<bool> HasCreditAsync(Guid companyId, string appCode, CancellationToken cancellationToken = default) =>
            !await serviceGate.IsStoppedAsync(companyId, appCode, cancellationToken) && await HasBalanceAsync(companyId, cancellationToken);

        private async Task<bool> HasBalanceAsync(Guid companyId, CancellationToken cancellationToken)
        {
            try
            {
                var setting = await settingsService.GetAsync(cancellationToken);
                var wallet = await GetWalletAsync(companyId, cancellationToken);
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
        public async Task<decimal?> GetSpendableUsdAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            try
            {
                return await GetWalletAsync(companyId, cancellationToken) is { } wallet ? Math.Max(0, wallet.LoadedUsd) : null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "AI kredisi okunamadı, soru bakiyeyle sınırlanmadı. CompanyId={CompanyId}", companyId);
                return null;
            }
        }

        /// <inheritdoc />
        public async Task<AiCreditStatus?> GetStatusAsync(Guid companyId, CancellationToken cancellationToken = default)
        {
            var wallet = await GetWalletAsync(companyId, cancellationToken);
            return wallet is null ? null : AiCreditCalculator.StatusOf(wallet, await settingsService.GetAsync(cancellationToken));
        }

        /// <inheritdoc />
        public async Task<IReadOnlyDictionary<Guid, AiCreditStatus>> GetStatusesAsync(
            IReadOnlyCollection<Guid> companyIds, CancellationToken cancellationToken = default)
        {
            var ids = companyIds.Distinct().ToList();
            var wallets = await context.AiCreditWallets.AsNoTracking()
                .Where(w => ids.Contains(w.CompanyId))
                .ToDictionaryAsync(w => w.CompanyId, cancellationToken);

            // Lisansı olmuş ama cüzdanı açılmamış şirket kredisiz görünür
            var missing = ids.Where(id => !wallets.ContainsKey(id)).ToList();
            if (missing.Count > 0)
            {
                var licensed = await context.Subscriptions.AsNoTracking()
                    .Where(s => missing.Contains(s.CompanyId))
                    .Select(s => s.CompanyId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
                foreach (var companyId in licensed)
                    if (await CreateWalletAsync(companyId, cancellationToken) is { } wallet)
                        wallets[companyId] = wallet;
            }

            var setting = await settingsService.GetAsync(cancellationToken);
            return wallets.ToDictionary(pair => pair.Key, pair => AiCreditCalculator.StatusOf(pair.Value, setting));
        }

        /// <inheritdoc />
        public async Task ChargeAsync(Guid companyId, decimal costUsd, CancellationToken cancellationToken = default)
        {
            if (costUsd <= 0)
                return;

            var changed = await context.AiCreditWallets
                .Where(w => w.CompanyId == companyId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.LoadedUsd, w => w.LoadedUsd - costUsd)
                    .SetProperty(w => w.PeriodUsedUsd, w => w.PeriodUsedUsd + costUsd)
                    .SetProperty(w => w.UpdatedDate, DateTime.Now), cancellationToken);
            if (changed == 0)
                return;

            // Bakiye düşüldü: uyarı adımının hatası düşümü geri almaz ve çağıranı yeniden denemeye (ikinci düşüme) götürmez
            try
            {
                await AlertIfNeededAsync(companyId, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "AI kredisi düşüldü, kredi uyarısına bakılamadı. CompanyId={CompanyId}", companyId);
            }
        }

        /// <inheritdoc />
        public async Task AddAsync(AiCreditEntry entry, CancellationToken cancellationToken = default)
        {
            await CreateWalletAsync(entry.CompanyId, cancellationToken);

            var now = DateTime.Now;
            var isLoad = entry.CreditUsd > 0;
            // Yüklemede harcanan sayacı sıfırlanır: ekrandaki "kalan" çubuğu son yüklemeye göredir
            await context.AiCreditWallets
                .Where(w => w.CompanyId == entry.CompanyId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.LoadedUsd, w => w.LoadedUsd + entry.CreditUsd)
                    .SetProperty(w => w.LastLoadUsd, w => isLoad ? entry.CreditUsd : w.LastLoadUsd)
                    .SetProperty(w => w.PeriodUsedUsd, w => isLoad ? 0m : w.PeriodUsedUsd)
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
            var wallet = await GetWalletAsync(companyId, cancellationToken);
            if (wallet is null)
                return null;

            var setting = await settingsService.GetAsync(cancellationToken);
            // Uyarı sınırının yarısı bırakılır: "azaldı" haberi gider, AI çalışmaya devam eder
            var keep = keepLowBalance ? Math.Round(wallet.LastLoadUsd * setting.LowCreditPercent / 100 / 2, 8) : 0;
            if (wallet.LoadedUsd - keep > 0)
                await ChargeAsync(companyId, wallet.LoadedUsd - keep, cancellationToken);
            return await GetStatusAsync(companyId, cancellationToken);
        }

        /// <summary>
        /// Şirketin cüzdanı. Lisansı olmuş şirkette yoksa boş (kredisiz) açılır; hiç lisansı olmamış ve kredi yüklenmemiş şirkette
        /// null (o zaman AI'ı Kredi Ayarları'ndaki "lisanssız kullanım" belirler).
        /// </summary>
        private async Task<AiCreditWallet?> GetWalletAsync(Guid companyId, CancellationToken cancellationToken)
        {
            var wallet = await FindWalletAsync(companyId, cancellationToken);
            if (wallet is not null || !await context.Subscriptions.AnyAsync(s => s.CompanyId == companyId, cancellationToken))
                return wallet;
            return await CreateWalletAsync(companyId, cancellationToken);
        }

        /// <summary>Cüzdan yoksa boş açar; aynı anda iki istek açmaya çalışırsa biri açar.</summary>
        private async Task<AiCreditWallet?> CreateWalletAsync(Guid companyId, CancellationToken cancellationToken)
        {
            var now = DateTime.Now;
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.AiCreditWallets (CompanyId, LoadedUsd, LastLoadUsd, PeriodUsedUsd, AlertLevel, UpdatedDate)
                SELECT {companyId}, 0, 0, 0, 0, {now}
                WHERE NOT EXISTS (SELECT 1 FROM dbo.AiCreditWallets WITH (UPDLOCK, HOLDLOCK) WHERE CompanyId = {companyId})
                """, cancellationToken);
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
