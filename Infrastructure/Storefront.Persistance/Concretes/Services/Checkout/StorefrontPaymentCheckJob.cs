using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <summary>
/// Sohbetteki kartlı ödemelerin yedek kontrolü (dbo.BackgroundJobs: STOREFRONT_PAYMENT_CHECK): PayTR'nin bildirimi ulaşmadıysa
/// ödeme PayTR'ye sorulur, sipariş yine oluşturulur. Ödeme başına ayrı kapsam açılır; birinin hatası diğerlerini durdurmaz.
/// </summary>
public sealed class StorefrontPaymentCheckJob(
    IStorefrontPaymentResultService paymentResultService,
    IServiceScopeFactory scopeFactory,
    ILogger<StorefrontPaymentCheckJob> logger) : IScheduledJob
{
    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.StorefrontPaymentCheck,
        "Sohbette kartla ödeme kontrolü",
        "Sohbette kartla yapılan ödemelerden sonucu gelmeyenleri PayTR'ye sorar; ödeme alındıysa siparişi siteye yazar.",
        IsEnabled: true,
        IntervalSeconds: 120,
        MaxParallelism: null,
        LockTimeoutSeconds: 900,
        []);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var paymentIds = await paymentResultService.GetUnresolvedAsync(cancellationToken);
        foreach (var paymentId in paymentIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var scope = scopeFactory.CreateAsyncScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<IStorefrontPaymentResultService>().ResolveAsync(paymentId);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Storefront ödemesi kontrol edilemedi, sonraki çalışmada yeniden denenecek: PaymentId={PaymentId}", paymentId);
            }
        }

        return paymentIds.Count;
    }
}
