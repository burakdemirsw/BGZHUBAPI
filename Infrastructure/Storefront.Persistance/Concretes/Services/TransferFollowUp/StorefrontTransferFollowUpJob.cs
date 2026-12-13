using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.TransferFollowUp;

/// <summary>
/// Havale takibinin zamanlanmış işi (dbo.BackgroundJobs: STOREFRONT_TRANSFER_FOLLOW_UP): sitenin bildirimiyle öne alınan ya da
/// kontrol saati gelen siparişlere bakar. Sipariş başına ayrı kapsam açılır; birinin hatası diğerlerini durdurmaz.
/// </summary>
public sealed class StorefrontTransferFollowUpJob(
    IStorefrontTransferFollowUpService followUpService,
    IBackgroundJobService backgroundJobService,
    IServiceScopeFactory scopeFactory,
    ILogger<StorefrontTransferFollowUpJob> logger) : IScheduledJob
{
    private static readonly StorefrontTransferFollowUpOptions Defaults = new();

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.StorefrontTransferFollowUp,
        "Sohbette havale takibi",
        "Sohbetten havaleyle verilen siparişin ödemesi onaylanınca müşteriye bildirir, gecikirse bir kez hatırlatır (takip: dbo.StorefrontTransferFollowUps).",
        IsEnabled: true,
        IntervalSeconds: 60,
        MaxParallelism: null,
        LockTimeoutSeconds: 900,
        [
            BackgroundJobSettingSeed.Int(nameof(StorefrontTransferFollowUpOptions.StartHour), "Başlangıç saati", "Bu saatten önce ödeme hatırlatması gönderilmez (Türkiye saati).", Defaults.StartHour, 0, 23),
            BackgroundJobSettingSeed.Int(nameof(StorefrontTransferFollowUpOptions.EndHour), "Bitiş saati", "Bu saatten sonra ödeme hatırlatması gönderilmez; ödeme onayı her saat bildirilir (Türkiye saati).", Defaults.EndHour, 1, 24)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var followUpIds = await followUpService.GetDueAsync(cancellationToken);
        if (followUpIds.Count == 0)
            return 0;

        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.StorefrontTransferFollowUp, Defaults, cancellationToken);
        var hour = StorefrontWorkingHours.ToTurkeyTime(DateTime.UtcNow).Hour;
        var canRemind = hour >= settings.StartHour && hour < settings.EndHour;

        var messages = 0;
        foreach (var followUpId in followUpIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                if (await scope.ServiceProvider.GetRequiredService<IStorefrontTransferFollowUpService>().CheckAsync(followUpId, canRemind, cancellationToken))
                    messages++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Havale takibi kontrol edilemedi, sonraki çalışmada yeniden denenecek: FollowUpId={FollowUpId}", followUpId);
            }
        }

        return messages;
    }
}
