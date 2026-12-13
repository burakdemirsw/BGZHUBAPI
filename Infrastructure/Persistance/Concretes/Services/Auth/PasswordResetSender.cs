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
    /// Kuyruktaki şifre sıfırlama isteklerini sırayla işler (kuyruk tüketicisi; zamanlanmış iş değildir). Tek tek
    /// işlendiği için aynı anda gelen istekler gönderim sınırlarını aşamaz.
    /// </summary>
    public sealed class PasswordResetSender : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly PasswordResetQueue _queue;
        private readonly ILogger<PasswordResetSender> _logger;

        public PasswordResetSender(IServiceScopeFactory scopeFactory, PasswordResetQueue queue, ILogger<PasswordResetSender> logger)
        {
            _scopeFactory = scopeFactory;
            _queue = queue;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await foreach (var email in _queue.ReadAllAsync(stoppingToken))
                {
                    try
                    {
                        await using var scope = _scopeFactory.CreateAsyncScope();
                        await scope.ServiceProvider.GetRequiredService<IPasswordResetCodeService>().SendAsync(email, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                    {
                        // Adres loga yazılmaz
                        _logger.LogError(ex, "Şifre sıfırlama isteği işlenemedi.");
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
