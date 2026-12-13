using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.Nebim;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>
/// Sıradaki şirketlerin Nebim prosedürlerini kurar (kuyruk tüketicisi; zamanlanmış iş değildir). API açılınca bu sürümün
/// prosedürleri kurulmamış şirketleri sıraya kendisi alır.
/// </summary>
public sealed class NebimProcedureSetupWorker(
    IServiceScopeFactory scopeFactory,
    NebimProcedureSetupQueue queue,
    ILogger<NebimProcedureSetupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Açılışı (Kestrel'in dinlemeye başlamasını) bekletmemek için arka plana geç
        await Task.Yield();

        try
        {
            await EnqueueOutdatedAsync(stoppingToken);

            await foreach (var companyId in queue.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<INebimProcedureSetupService>().RunAsync(companyId, stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Nebim prosedür kurulumu tamamlanamadı. CompanyId={CompanyId}", companyId);
                }
                finally
                {
                    queue.Complete(companyId);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanıyor
        }
    }

    private async Task EnqueueOutdatedAsync(CancellationToken cancellationToken)
    {
        if (!queue.IsAutomatic)
            return;

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var companyIds = await scope.ServiceProvider.GetRequiredService<INebimProcedureSetupService>().GetOutdatedCompanyIdsAsync(cancellationToken);
            companyIds.ForEach(queue.EnqueueAutomatic);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Nebim prosedürleri güncellenecek şirketler okunamadı.");
        }
    }
}
