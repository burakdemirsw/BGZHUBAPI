using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.DTOs.BackgroundJobs;
using Application.Services;
using Application.Services.BackgroundJobs;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Services.MarketplaceQuestions;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Süresi dolmak üzere olan sorular için telefon bildirimi işi (dbo.BackgroundJobs: MARKETPLACE_QUESTION_DEADLINE_PUSH,
/// varsayılan 15 dakikada bir). Kaç saat kala bildirileceği şirketin Bildirim Ayarları'ndadır; bir soru bir kez
/// bildirilir (dbo.PushNotificationLogs).
/// </summary>
public sealed class MarketplaceQuestionDeadlinePushJob(
    IMarketplaceQuestionPushNotifier notifier,
    ISubscriptionServiceGate serviceGate,
    IOptions<MarketplaceQuestionDeadlinePushOptions> options) : IScheduledJob
{
    private readonly MarketplaceQuestionDeadlinePushOptions _defaults = options.Value;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.MarketplaceQuestionDeadlinePush,
        "Pazaryeri soru süre bildirimi",
        "Süresi dolmak üzere olan cevaplanmamış sorular için soruların menüsüne yetkili kullanıcılara telefon bildirimi gönderir (takip: dbo.PushNotificationLogs).",
        _defaults.Enabled,
        _defaults.PollSeconds,
        null,
        _defaults.LockMinutes * 60,
        []);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var stoppedCompanyIds = await serviceGate.GetStoppedCompanyIdsAsync(AppCodes.MarketplaceQuestions, cancellationToken);
        var companyIds = (await notifier.GetDeadlineCandidateCompanyIdsAsync(cancellationToken))
            .FindAll(companyId => !stoppedCompanyIds.Contains(companyId));
        var notified = 0;
        foreach (var companyId in companyIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            notified += await notifier.NotifyDeadlinesAsync(companyId, cancellationToken);
        }
        return notified;
    }
}
