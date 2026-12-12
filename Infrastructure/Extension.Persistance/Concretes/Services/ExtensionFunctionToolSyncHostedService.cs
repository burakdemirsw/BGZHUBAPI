using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services
{
    /// <summary>
    /// API açılırken koddaki AI araçlarını dbo.ExtensionFunctionTools'a eşitler: sohbet yalnız tabloda kayıtlı ve izinli
    /// araçları kullandığı için yeni eklenen araç kaydı açılmadan sohbete çıkmaz. Açılışı bekletmez; eşitleme
    /// yapılamazsa API yine açılır (uyarı loglanır), araçlar son kayıtlı hâliyle çalışır.
    /// </summary>
    public sealed class ExtensionFunctionToolSyncHostedService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ExtensionFunctionToolSyncHostedService> _logger;

        public ExtensionFunctionToolSyncHostedService(
            IServiceScopeFactory scopeFactory,
            ILogger<ExtensionFunctionToolSyncHostedService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Açılışı (Kestrel'in dinlemeye başlamasını) bekletmemek için arka plana geç
            await Task.Yield();

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var toolService = scope.ServiceProvider.GetRequiredService<IExtensionFunctionToolService>();
                var result = await toolService.SyncFromCodeAsync();

                _logger.LogInformation(
                    "AI araçları koddan eşitlendi. Eklenen={Inserted}, Güncellenen={Updated}, Değişmeyen={Unchanged}",
                    result.InsertedCount, result.UpdatedCount, result.UnchangedCount);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "AI araçları koddan eşitlenemedi; araçlar tablodaki son kayıtlarıyla çalışır.");
            }
        }
    }
}
