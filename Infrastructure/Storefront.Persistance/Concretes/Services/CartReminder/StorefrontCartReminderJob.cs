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

namespace Storefront.Persistance.Concretes.Services.CartReminder;

/// <summary>
/// Yarım kalan sepet hatırlatmasının zamanlanmış işi (dbo.BackgroundJobs: STOREFRONT_CART_REMINDER). Sepet başına ayrı kapsam
/// açılır; birinin hatası diğerlerini durdurmaz.
/// </summary>
public sealed class StorefrontCartReminderJob(
    IStorefrontCartReminderService reminderService,
    IBackgroundJobService backgroundJobService,
    IServiceScopeFactory scopeFactory,
    ILogger<StorefrontCartReminderJob> logger) : IScheduledJob
{
    private static readonly StorefrontCartReminderOptions Defaults = new();

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.StorefrontCartReminder,
        "Yarım kalan sepet hatırlatması",
        "Sohbette doldurulup siparişe dönmeyen sepeti, kampanya SMS'ine izin veren müşteriye bir kez SMS ile hatırlatır (kayıt: dbo.StorefrontCartReminders).",
        IsEnabled: true,
        IntervalSeconds: 300,
        MaxParallelism: null,
        LockTimeoutSeconds: 900,
        [
            BackgroundJobSettingSeed.Int(nameof(StorefrontCartReminderOptions.StartHour), "Başlangıç saati", "Bu saatten önce hatırlatma gönderilmez (Türkiye saati).", Defaults.StartHour, 0, 23),
            BackgroundJobSettingSeed.Int(nameof(StorefrontCartReminderOptions.EndHour), "Bitiş saati", "Bu saatten sonra hatırlatma gönderilmez; sabah gider (Türkiye saati).", Defaults.EndHour, 1, 24)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.StorefrontCartReminder, Defaults, cancellationToken);
        var hour = StorefrontWorkingHours.ToTurkeyTime(DateTime.UtcNow).Hour;
        if (hour < settings.StartHour || hour >= settings.EndHour)
            return 0;

        var sent = 0;
        foreach (var cartId in await reminderService.GetDueAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                if (await scope.ServiceProvider.GetRequiredService<IStorefrontCartReminderService>().SendAsync(cartId, cancellationToken))
                    sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Sepet hatırlatması gönderilemedi, sonraki çalışmada yeniden denenecek: CartId={CartId}", cartId);
            }
        }

        return sent;
    }
}
