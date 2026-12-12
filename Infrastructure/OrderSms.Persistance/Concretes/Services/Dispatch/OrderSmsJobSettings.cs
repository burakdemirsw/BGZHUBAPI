using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderSms.Application.DTOs;

namespace OrderSms.Persistance.Concretes.Services.Dispatch;

/// <summary>
/// Gönderim işinin (dbo.BackgroundJobs: ORDER_SMS_DISPATCH) parametreleri ve açık / kapalı durumu. Parametreler Arka Plan
/// Servisleri ekranından değiştirilir; appsettings → OrderSmsDispatch varsayılandır.
/// </summary>
public sealed class OrderSmsJobSettings(
    IBackgroundJobService backgroundJobService,
    IOptions<OrderSmsDispatchOptions> options,
    ILogger<OrderSmsJobSettings> logger)
{
    /// <summary>İşin parametreleri; okunamazsa hata fırlatır (arka plan işi turu).</summary>
    public Task<OrderSmsDispatchOptions> BindAsync(CancellationToken cancellationToken)
        => backgroundJobService.BindSettingsAsync(BackgroundJobCodes.OrderSmsDispatch, CopyDefaults(options.Value), cancellationToken);

    /// <summary>
    /// Panelden ve bildirimden çağrılan akışlar iş henüz kaydedilmemişken de (uygulama ilk açılışta) çalışabilsin diye
    /// parametreler okunamazsa appsettings varsayılanları kullanılır.
    /// </summary>
    public async Task<OrderSmsDispatchOptions> BindOrDefaultsAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await BindAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "E-Ticaret SMS iş parametreleri okunamadı; varsayılanlar kullanılıyor.");
            return CopyDefaults(options.Value);
        }
    }

    /// <summary>İş açık mı; iş henüz kaydedilmediyse (uygulama ilk açılış) ya da okunamazsa kapalı sayılır.</summary>
    public async Task<bool> IsJobEnabledAsync(CancellationToken cancellationToken)
    {
        try
        {
            var job = await backgroundJobService.GetByCodeAsync(BackgroundJobCodes.OrderSmsDispatch, cancellationToken);
            return job.IsEnabled;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "E-Ticaret SMS: arka plan işinin durumu okunamadı.");
            return false;
        }
    }

    /// <summary>Parametreler varsayılan nesnesinin üzerine yazıldığından her okumada kopya verilir.</summary>
    private static OrderSmsDispatchOptions CopyDefaults(OrderSmsDispatchOptions source) => new()
    {
        Enabled = source.Enabled,
        PollSeconds = source.PollSeconds,
        OverlapMinutes = source.OverlapMinutes,
        WebhookFallbackScanMinutes = source.WebhookFallbackScanMinutes,
        MaxOrdersPerRun = source.MaxOrdersPerRun,
        MaxTryCount = source.MaxTryCount,
        RetryDelayMinutes = source.RetryDelayMinutes,
        TrackingWaitHours = source.TrackingWaitHours,
    };
}
