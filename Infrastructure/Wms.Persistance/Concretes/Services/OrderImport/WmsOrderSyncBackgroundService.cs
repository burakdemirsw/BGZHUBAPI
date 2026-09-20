using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Services;

namespace Wms.Persistance.Concretes.Services.OrderImport
{
    /// <summary>
    /// Belirli aralıklarla tüm şirketlerin senkronu açık mağazalarından sipariş çeker.
    /// Scoped servisler (DbContext) her turda yeni bir scope içinde çözülür.
    /// </summary>
    public sealed class WmsOrderSyncBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly WmsOrderSyncOptions _options;
        private readonly ILogger<WmsOrderSyncBackgroundService> _logger;

        public WmsOrderSyncBackgroundService(
            IServiceScopeFactory scopeFactory,
            IOptions<WmsOrderSyncOptions> options,
            ILogger<WmsOrderSyncBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Enabled)
            {
                _logger.LogInformation("WmsOrderSyncBackgroundService kapalı (WmsOrderSync:Enabled=false); yalnızca HTTP ile tetiklenir.");
                return;
            }

            var interval = TimeSpan.FromMinutes(Math.Max(1, _options.IntervalMinutes));
            _logger.LogInformation("WmsOrderSyncBackgroundService başlatıldı. Interval={Interval}", interval);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var syncService = scope.ServiceProvider.GetRequiredService<IWmsOrderSyncService>();
                    await syncService.SyncAllAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "WMS sipariş senkron turu beklenmeyen hata ile bitti.");
                }

                try
                {
                    await Task.Delay(interval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            _logger.LogInformation("WmsOrderSyncBackgroundService durduruldu.");
        }
    }
}
