using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.BackgroundJobs;

/// <summary>
/// Tüm zamanlanmış işlerin (<see cref="IScheduledJob"/>) ortak zamanlayıcısı. Her iş kendi döngüsünde çalışır;
/// uzun süren bir iş diğerlerini bekletmez. Döngü 15 saniyede bir dbo.BackgroundJobs'u okur: iş açık ve zamanı
/// gelmişse kilidi alıp kendi scope'unda çalıştırır, sonucu satıra yazar. Açma/kapama ve aralık değişikliği
/// uygulama yeniden başlatılmadan yansır.
/// </summary>
public sealed class ScheduledJobHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<ScheduledJobHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan Heartbeat = TimeSpan.FromSeconds(15);
    private readonly string _instanceName = $"{Environment.MachineName}:{Environment.ProcessId}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        List<BackgroundJobDefinition> definitions;
        using (var scope = scopeFactory.CreateScope())
        {
            definitions = scope.ServiceProvider.GetServices<IScheduledJob>().Select(j => j.Definition).ToList();
        }

        if (definitions.Count == 0)
            return;

        logger.LogInformation("Zamanlayıcı başlatıldı. Instance={Instance}, Jobs={Jobs}", _instanceName, string.Join(", ", definitions.Select(d => d.Code)));
        await Task.WhenAll(definitions.Select(d => RunJobLoopAsync(d, stoppingToken)));
    }

    private async Task RunJobLoopAsync(BackgroundJobDefinition definition, CancellationToken stoppingToken)
    {
        var isRegistered = false;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var jobService = scope.ServiceProvider.GetRequiredService<IBackgroundJobService>();

                // Tablo henüz kurulmadıysa (migration çalışmadı) hata loglanır ve sonraki turda yeniden denenir.
                if (!isRegistered)
                {
                    await jobService.EnsureRegisteredAsync(definition, stoppingToken);
                    isRegistered = true;
                }

                var lease = await jobService.TryAcquireAsync(definition.Code, _instanceName, stoppingToken);
                if (lease is not null)
                    await ExecuteLeaseAsync(jobService, lease, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Zamanlayıcı turu başarısız. Job={Job}", definition.Code);
            }

            try
            {
                await Task.Delay(Heartbeat, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>İşi ayrı scope'ta çalıştırır; sonucu (başarılı/hatalı) her durumda satıra yazar ve kilidi bırakır.</summary>
    private async Task ExecuteLeaseAsync(IBackgroundJobService jobService, BackgroundJobLease lease, CancellationToken stoppingToken)
    {
        try
        {
            using var runScope = scopeFactory.CreateScope();
            var job = runScope.ServiceProvider.GetServices<IScheduledJob>().First(j => j.Definition.Code == lease.Code);

            var processedCount = await job.ExecuteAsync(lease, stoppingToken);
            await jobService.CompleteAsync(lease, true, processedCount, null, CancellationToken.None);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            await jobService.CompleteAsync(lease, false, null, "Uygulama kapanırken iş yarıda kesildi.", CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Arka plan işi başarısız. Job={Job}", lease.Code);
            await jobService.CompleteAsync(lease, false, null, ex.Message, CancellationToken.None);
        }
    }
}
