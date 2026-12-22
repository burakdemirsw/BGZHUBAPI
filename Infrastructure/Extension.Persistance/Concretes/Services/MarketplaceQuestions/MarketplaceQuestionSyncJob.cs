using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Services.MarketplaceQuestions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Pazaryeri soru senkronunun zamanlanmış işi (dbo.BackgroundJobs: MARKETPLACE_QUESTION_SYNC). Her çalışmada
/// zamanı gelmiş şirket + pazaryeri hedeflerini alır ve sınırlı paralellikle tarar; her hedef kendi scope'unda
/// (ayrı DbContext) çalışır, bir şirketin hatası diğerlerini etkilemez.
/// </summary>
public sealed class MarketplaceQuestionSyncJob(
    IServiceScopeFactory scopeFactory,
    IMarketplaceQuestionSyncService syncService,
    IBackgroundJobService backgroundJobService,
    IOptions<MarketplaceQuestionSyncOptions> options,
    ILogger<MarketplaceQuestionSyncJob> logger) : IScheduledJob
{
    private readonly MarketplaceQuestionSyncOptions _defaults = options.Value;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.MarketplaceQuestionSync,
        "Pazaryeri soru senkronu",
        "Trendyol / Hepsiburada / Beymen müşteri sorularını şirket bazında çeker (takip: dbo.MarketplaceQuestionSyncStates).",
        _defaults.Enabled,
        _defaults.PollSeconds,
        _defaults.MaxParallelTargets,
        _defaults.LockMinutes * 60,
        [
            BackgroundJobSettingSeed.Int(nameof(MarketplaceQuestionSyncOptions.MaxTargetsPerPoll), "Tur başına hedef", "Bir çalışmada alınan en fazla şirket + pazaryeri hedefi.", _defaults.MaxTargetsPerPoll, 1, 1000),
            BackgroundJobSettingSeed.Int(nameof(MarketplaceQuestionSyncOptions.DefaultIntervalMinutes), "Varsayılan şirket aralığı (dk)", "Yeni şirket takibi açılırken kullanılan tarama aralığı.", _defaults.DefaultIntervalMinutes, 1, 1440),
            BackgroundJobSettingSeed.Int(nameof(MarketplaceQuestionSyncOptions.InitialLookbackDays), "Geriye bakma (gün)", "İlk taramada ve açık soruların yeniden taranmasında geriye bakılan en uzun süre.", _defaults.InitialLookbackDays, 1, 90),
            BackgroundJobSettingSeed.Int(nameof(MarketplaceQuestionSyncOptions.OverlapMinutes), "Örtüşme (dk)", "Pencere başı kaldığı yerden bu kadar geriden başlar; sınırdaki sorular kaçmaz.", _defaults.OverlapMinutes, 0, 10080),
            BackgroundJobSettingSeed.Int(nameof(MarketplaceQuestionSyncOptions.OpenQuestionRefreshMinutes), "Açık soruları yenileme (dk)",
                "Trendyol ve Beymen'de açık kalan soruların durumu (pazaryeri panelinden cevaplanan) bu aralıkla en eski açık sorudan itibaren yeniden okunur; öteki turlar kaldığı yerden devam eder.",
                _defaults.OpenQuestionRefreshMinutes, 15, 1440),
            BackgroundJobSettingSeed.Int(nameof(MarketplaceQuestionSyncOptions.MaxQuestionsPerRun), "Tarama başına soru", "Tek hedef taramasında işlenen en fazla soru; aşılırsa kaldığı yerden devam eder.", _defaults.MaxQuestionsPerRun, 1, 100000),
            BackgroundJobSettingSeed.Int(nameof(MarketplaceQuestionSyncOptions.LockMinutes), "Hedef kilit süresi (dk)", "Şirket hedefinin kilidi bu süre sonunda düşer.", _defaults.LockMinutes, 1, 1440),
            BackgroundJobSettingSeed.Bool(nameof(MarketplaceQuestionSyncOptions.IsCompanySyncEnabled), "Şirket sorularını otomatik çek",
                "Açıksa bütün şirketlerin pazaryeri soruları düzenli çekilir. Kapatılırsa yalnız otomatik cevaplaması açık şirketlerin soruları çekilir.",
                _defaults.IsCompanySyncEnabled)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.MarketplaceQuestionSync, _defaults, cancellationToken);

        // Yeni bağlanan pazaryerleri için durum satırı açılır; ilk taramaları hemen sıraya girer.
        await syncService.EnsureSyncStatesAsync(cancellationToken);
        var dueIds = await syncService.GetDueSyncStateIdsAsync(settings.MaxTargetsPerPoll, cancellationToken);
        if (dueIds.Count == 0)
            return 0;

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(1, lease.MaxParallelism ?? settings.MaxParallelTargets),
            CancellationToken = cancellationToken
        };

        await Parallel.ForEachAsync(dueIds, parallelOptions, async (syncStateId, ct) =>
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var targetSyncService = scope.ServiceProvider.GetRequiredService<IMarketplaceQuestionSyncService>();
                await targetSyncService.SyncStateAsync(syncStateId, cancellationToken: ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Hedefin hatası kendi durum satırına yazıldı; iş diğer hedeflerle devam eder.
                logger.LogError(ex, "Pazaryeri soru senkronu hedefi başarısız. SyncStateId={SyncStateId}", syncStateId);
            }
        });

        return dueIds.Count;
    }
}
