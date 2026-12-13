using System;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Inbox.Persistance.Concretes.Services.Projection;

/// <summary>
/// Sıradaki kayıtları Mesaj Merkezi'ne işler ve açık ekranlara bildirir. Tek tek işler: bir konuşmanın art arda gelen
/// değişiklikleri sırasıyla yazılır. Hata yalnız loglanır; kaydı eşitleme işi (INBOX_SYNC) yeniden dener.
/// </summary>
public sealed class InboxProjectionWorker(
    IInboxProjectionQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<InboxProjectionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var item in queue.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await ProcessAsync(item, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(ex, "Mesaj Merkezi: kayıt işlenemedi, eşitleme işi yeniden deneyecek. Source={SourceCode}, Id={SourceId}", item.SourceCode, item.SourceId);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanıyor
        }
    }

    private async Task ProcessAsync(InboxQueueItem item, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var notifier = scope.ServiceProvider.GetRequiredService<IInboxNotifier>();

        if (item.TypingCompanyId is { } companyId)
        {
            await notifier.NotifyAsync(companyId, new InboxActivityNotification(item.SourceId, InboxCodes.ActivityKinds.Typing));
            return;
        }

        var result = await scope.ServiceProvider.GetRequiredService<IInboxProjector>().ProjectAsync(item.SourceCode, item.SourceId, cancellationToken);
        if (result is not null)
            await notifier.NotifyAsync(result.CompanyId, InboxNotifications.From(result));
    }
}
