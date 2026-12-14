using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.OperatorRequest;

/// <summary>
/// İdare etme modunun zamanlanmış işi (dbo.BackgroundJobs: STOREFRONT_OPERATOR_WAIT). Sohbet başına ayrı kapsam açılır; birinin
/// hatası diğerlerini durdurmaz.
/// </summary>
public sealed class StorefrontOperatorWaitJob(
    IStorefrontOperatorWaitService waitService,
    IServiceScopeFactory scopeFactory,
    ILogger<StorefrontOperatorWaitJob> logger) : IScheduledJob
{
    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.StorefrontOperatorWait,
        "Sohbette idare etme modu",
        "Yetkiliye bildirilen talebe mağaza süresinde cevap yazmazsa müşteriye bir kez talebinin iletildiğini yazar (zamanı: dbo.StorefrontChatSessions.OperatorWaitMessageDate).",
        IsEnabled: true,
        IntervalSeconds: 60,
        MaxParallelism: null,
        LockTimeoutSeconds: 300,
        []);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var sent = 0;
        foreach (var sessionId in await waitService.GetDueAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                if (await scope.ServiceProvider.GetRequiredService<IStorefrontOperatorWaitService>().SendAsync(sessionId, cancellationToken))
                    sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "İdare etme mesajı yazılamadı, sonraki çalışmada yeniden denenecek: SessionId={SessionId}", sessionId);
            }
        }

        return sent;
    }
}
