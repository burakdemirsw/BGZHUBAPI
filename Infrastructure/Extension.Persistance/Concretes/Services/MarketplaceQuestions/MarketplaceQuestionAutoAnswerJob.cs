using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.BackgroundJobs;
using Application.Services;
using Application.Services.BackgroundJobs;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Services.MarketplaceQuestions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Pazaryeri sorularını AI ile otomatik cevaplama işi (dbo.BackgroundJobs: MARKETPLACE_QUESTION_AUTO_ANSWER, varsayılan
/// 5 dakikada bir). Yalnızca Soru &amp; Cevap AI ayarında otomatik cevaplaması açık şirketler işlenir; her şirket kendi
/// scope'unda (ayrı DbContext) çalışır, bir şirketin hatası diğerlerini etkilemez.
/// </summary>
public sealed class MarketplaceQuestionAutoAnswerJob(
    IServiceScopeFactory scopeFactory,
    IMarketplaceQuestionAiSettingService aiSettingService,
    IBackgroundJobService backgroundJobService,
    ISubscriptionServiceGate serviceGate,
    IOptions<MarketplaceQuestionAutoAnswerOptions> options,
    ILogger<MarketplaceQuestionAutoAnswerJob> logger) : IScheduledJob
{
    private readonly MarketplaceQuestionAutoAnswerOptions _defaults = options.Value;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.MarketplaceQuestionAutoAnswer,
        "Pazaryeri soru otomatik cevaplama",
        "Otomatik cevaplaması açık şirketlerin açık sorularına AI taslağı üretir; kontrol istemeyenleri gönderir (takip: dbo.MarketplaceQuestionAiDrafts).",
        _defaults.Enabled,
        _defaults.PollSeconds,
        _defaults.MaxParallelCompanies,
        _defaults.LockMinutes * 60,
        [
            BackgroundJobSettingSeed.Int(nameof(MarketplaceQuestionAutoAnswerOptions.MaxQuestionsPerCompany), "Tur başına soru (şirket)", "Bir çalışmada şirket başına işlenen en fazla soru; cevap süresi en yakın olanlar önce.", _defaults.MaxQuestionsPerCompany, 1, 500),
            BackgroundJobSettingSeed.Bool(nameof(MarketplaceQuestionAutoAnswerOptions.SyncBeforeAnswer), "Önce soruları çek", "Cevaplamadan önce şirketin soruları pazaryerinden çekilir; yeni sorular senkron aralığını beklemez.", _defaults.SyncBeforeAnswer),
            BackgroundJobSettingSeed.Int(nameof(MarketplaceQuestionAutoAnswerOptions.LockMinutes), "Kilit süresi (dk)", "İşin kilidi bu süre sonunda düşer.", _defaults.LockMinutes, 1, 1440)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.MarketplaceQuestionAutoAnswer, _defaults, cancellationToken);

        var stoppedCompanyIds = await serviceGate.GetStoppedCompanyIdsAsync(AppCodes.MarketplaceQuestions, cancellationToken);
        var companyIds = (await aiSettingService.GetAutoAnswerCompanyIdsAsync(cancellationToken))
            .FindAll(companyId => !stoppedCompanyIds.Contains(companyId));
        if (companyIds.Count == 0)
            return 0;

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(1, lease.MaxParallelism ?? settings.MaxParallelCompanies),
            CancellationToken = cancellationToken
        };

        var processed = 0;
        await Parallel.ForEachAsync(companyIds, parallelOptions, async (companyId, ct) =>
        {
            try
            {
                using var scope = scopeFactory.CreateScope();

                if (settings.SyncBeforeAnswer)
                {
                    // Senkron kendi kilidini alır; o an senkron işi aynı şirketi tarıyorsa bu adım atlanır.
                    var syncService = scope.ServiceProvider.GetRequiredService<IMarketplaceQuestionSyncService>();
                    await syncService.SyncCompanyAsync(new MarketplaceQuestionSyncRequest(companyId), ct);
                }

                var answerService = scope.ServiceProvider.GetRequiredService<IMarketplaceQuestionAnswerService>();
                var result = await answerService.AutoAnswerCompanyAsync(companyId, settings.MaxQuestionsPerCompany, ct);
                Interlocked.Add(ref processed, result.Processed);

                if (result.Processed > 0)
                    logger.LogInformation(
                        "Soru otomatik cevaplama. CompanyId={CompanyId} İşlenen={Processed} Gönderilen={Sent} Kontrolde={Pending} TestModu={TestMode} Hatalı={Failed}",
                        companyId, result.Processed, result.Sent, result.PendingReview, result.TestMode, result.Failed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Soru otomatik cevaplama şirkette başarısız. CompanyId={CompanyId}", companyId);
            }
        });

        return processed;
    }
}
