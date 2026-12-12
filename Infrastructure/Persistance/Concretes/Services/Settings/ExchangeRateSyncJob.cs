#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Application.DTOs.BackgroundJobs;
using Application.DTOs.ExchangeRate;
using Application.Services;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Döviz kuru işi (dbo.BackgroundJobs: EXCHANGE_RATE_SYNC, varsayılan saatte bir). TCMB'nin güncel bülteninden
    /// <see cref="ExchangeRateOptions.Currencies"/> parametresindeki dövizleri (varsayılan USD, EUR, GBP) yerel para
    /// ("TRY") karşılığı olarak dbo.ExchangeRates'e yazar, ardından yerel para karşılığı boş kalan AI loglarını logun
    /// gününe ait kurla doldurur. Yazılan kurlar Döviz Kurları ekranında (/admin/exchange-rates) listelenir.
    /// </summary>
    public sealed class ExchangeRateSyncJob(
        IExchangeRateService exchangeRateService,
        IAiRequestLogService aiRequestLogService,
        IBackgroundJobService backgroundJobService,
        IOptions<ExchangeRateOptions> options,
        ILogger<ExchangeRateSyncJob> logger) : IScheduledJob
    {
        private readonly ExchangeRateOptions _defaults = options.Value;

        public BackgroundJobDefinition Definition => new(
            BackgroundJobCodes.ExchangeRateSync,
            "Döviz kuru (TCMB)",
            "Döviz kurlarını (varsayılan USD, EUR, GBP) TCMB bülteninden TL karşılığı olarak çeker (dbo.ExchangeRates); AI maliyetinin TL karşılığı USD kuruyla hesaplanır.",
            _defaults.Enabled,
            _defaults.PollSeconds,
            null,
            _defaults.LockMinutes * 60,
            [
                new BackgroundJobSettingSeed(nameof(ExchangeRateOptions.Currencies), "Çekilen dövizler",
                    "TCMB bülteninden çekilecek dövizler, virgülle (ör. USD,EUR,GBP). USD her zaman çekilir.",
                    BackgroundJobSettingDataTypes.String, _defaults.Currencies),
                BackgroundJobSettingSeed.Int(nameof(ExchangeRateOptions.MaxBackfillRows), "Tur başına AI logu",
                    "Bir çalışmada TL maliyeti doldurulan en fazla AI logu (kur yokken yazılanlar, eski loglar).", _defaults.MaxBackfillRows, 1, 100000),
                BackgroundJobSettingSeed.Int(nameof(ExchangeRateOptions.MaxHistoryFetchesPerRun), "Tur başına geçmiş bülten",
                    "Eski loglar için TCMB'den çekilen en fazla geçmiş gün bülteni (hafta sonu / tatil denemeleri dahil).", _defaults.MaxHistoryFetchesPerRun, 0, 1000)
            ]);

        public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
        {
            var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.ExchangeRateSync, _defaults, cancellationToken);

            // Güncel bülten alınamazsa (TCMB'ye erişilemedi) iş hata ile biter; eski loglar yine de mevcut kurlarla
            // doldurulsun diye hata sona saklanır.
            Exception? fetchError = null;
            var savedRates = 0;
            try
            {
                savedRates = await exchangeRateService.FetchLatestAsync(settings.Currencies, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                fetchError = ex;
                logger.LogWarning(ex, "Güncel TCMB kur bülteni alınamadı.");
            }

            var filledLogs = await aiRequestLogService.FillMissingLocalCostsAsync(
                settings.MaxBackfillRows, settings.MaxHistoryFetchesPerRun, cancellationToken);

            if (fetchError is not null)
                throw new InvalidOperationException($"Güncel kur bülteni alınamadı: {fetchError.Message}", fetchError);

            return savedRates + filledLogs;
        }
    }
}
