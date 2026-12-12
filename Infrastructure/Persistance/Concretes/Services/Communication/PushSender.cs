using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Kuyruktaki telefon bildirimlerini gönderir (kuyruk tüketicisi; zamanlanmış iş değildir). Her iş kendi scope'unda
    /// çalışır, bir işin hatası diğerlerini durdurmaz.
    /// </summary>
    public sealed class PushSender : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly PushQueue _queue;
        private readonly ILogger<PushSender> _logger;

        public PushSender(IServiceScopeFactory scopeFactory, PushQueue queue, ILogger<PushSender> logger)
        {
            _scopeFactory = scopeFactory;
            _queue = queue;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await foreach (var job in _queue.ReadAllAsync(stoppingToken))
                {
                    try
                    {
                        await using var scope = _scopeFactory.CreateAsyncScope();
                        await scope.ServiceProvider.GetRequiredService<IPushNotificationService>().DeliverAsync(job, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogError(ex, "Telefon bildirimleri gönderilemedi. Alıcı sayısı: {Count}", job.UserIds.Count);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Uygulama kapanıyor
            }
        }
    }
}
