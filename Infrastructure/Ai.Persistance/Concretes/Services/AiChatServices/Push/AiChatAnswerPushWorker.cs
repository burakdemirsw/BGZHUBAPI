using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Push;

/// <summary>
/// Bekleme süresi dolan cevapları denetler (kuyruk tüketicisi; zamanlanmış iş değildir). Süre bütün cevaplarda aynı
/// olduğundan kuyruğun başındaki her zaman süresi ilk dolacak olandır.
/// </summary>
public sealed class AiChatAnswerPushWorker(AiChatAnswerPushQueue queue, IServiceScopeFactory scopeFactory) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var pending in queue.ReadAllAsync(stoppingToken))
            {
                var remaining = pending.DueDate - DateTime.UtcNow;
                if (remaining > TimeSpan.Zero)
                    await Task.Delay(remaining, stoppingToken);

                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IAiChatPushNotifier>()
                    .NotifyAnswerIfUnseenAsync(pending.Answer, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor
        }
    }
}
