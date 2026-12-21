using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Constants;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Evaluation;
using SmartAlerts.Persistance.Concretes.Services.Reading;
using SmartAlerts.Persistance.Concretes.Services.Triggers;
using Wms.Application.Services;

namespace SmartAlerts.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Sıradan alınan bildirimi işler: siparişi ya da ürünü siteden okur, kaydeder ve şirketin açık otomasyonlarına verir. Ürün
/// listesinin tamamı da buradan okunur. Uygulama kapalıysa, site izlenmiyorsa ya da lisans bittiyse bildirim atlanır.
/// </summary>
public sealed class SmartAlertWebhookProcessor(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertRepository<SmartAlertSetting> settingRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    ISmartAlertOrderRepository orderRepository,
    IEnumerable<IWmsOrderSourceAdapter> orderAdapters,
    SmartAlertProductReader productReader,
    SmartAlertAutomationReader automationReader,
    SmartAlertEvaluator evaluator,
    SmartAlertExpiry expiry,
    ISubscriptionServiceGate serviceGate,
    SmartAlertWebhookQueue queue,
    ILogService logService,
    ILogger<SmartAlertWebhookProcessor> logger)
{
    private const string LogSource = "SmartAlerts";

    /// <summary>Bir siparişte stoğu yeniden okunan en fazla ürün.</summary>
    private const int MaxOrderProducts = 20;

    /// <summary>API kapanırken yarım kalan ürün listesi okuması bu kadar eskiyse yeniden başlatılmaz (Yenile'ye basılır).</summary>
    private static readonly TimeSpan ResumeWindow = TimeSpan.FromDays(1);

    internal async Task ProcessAsync(SmartAlertNotice notice, CancellationToken cancellationToken)
    {
        var channel = await GetWatchedChannelAsync(notice.CompanyId, notice.CompanyExtensionId, cancellationToken);
        if (channel is null)
            return;

        if (notice.Kind == SmartAlertNoticeKind.ProductSync)
        {
            await SyncProductsAsync(channel, cancellationToken);
            return;
        }

        if (!channel.IsReady || !await IsRunningAsync(notice.CompanyId, cancellationToken))
            return;

        var automations = await automationReader.GetEnabledAsync(notice.CompanyId, cancellationToken);
        if (automations.Count > 0)
        {
            if (notice.Kind == SmartAlertNoticeKind.Product && notice.Lookup is { } lookup)
            {
                var changes = await productReader.ReadAsync(channel, [lookup], cancellationToken);
                await evaluator.EvaluateProductsAsync(notice.CompanyId, automations, changes, cancellationToken);
            }
            else if (notice.Kind == SmartAlertNoticeKind.Order)
            {
                await ProcessOrderAsync(channel, notice.Value, automations, cancellationToken);
            }
        }

        await expiry.ResolveExpiredAsync(notice.CompanyId, cancellationToken);
        await expiry.CleanupAsync(notice.CompanyId, cancellationToken);
    }

    /// <summary>
    /// Açılışta: yarım kalan ürün listesi okumalarını yeniden sıraya alır. Ürünlerinin varyasyonları hiç okunmamış site
    /// (varyasyonlar eklenmeden önce okunan) de bir kez yeniden okunur: ürün seçme penceresi varyasyonları ancak böyle gösterir.
    /// </summary>
    internal async Task ResumeProductSyncsAsync(CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow - ResumeWindow;
        var sources = await sourceRepository
            .GetWhere(s => s.IsEnabled, tracking: false)
            .Select(s => new
            {
                s.CompanyId,
                s.CompanyExtensionId,
                IsUnfinished = s.LastProductError == null && s.LastProductRunDate >= since
                               && (s.LastProductSuccessDate == null || s.LastProductSuccessDate < s.LastProductRunDate)
            })
            .ToListAsync(cancellationToken);

        foreach (var source in sources)
        {
            if (source.IsUnfinished || await productReader.NeedsVariantReadAsync(source.CompanyExtensionId, cancellationToken))
                queue.Enqueue(new SmartAlertNotice(SmartAlertNoticeKind.ProductSync, source.CompanyId, source.CompanyExtensionId));
        }
    }

    private async Task ProcessOrderAsync(
        SmartAlertChannel channel, string orderKey, List<SmartAlertAutomationState> automations, CancellationToken cancellationToken)
    {
        var adapter = orderAdapters.FirstOrDefault(a => ExtensionCodeNormalizer.Normalize(a.ProviderCode) == channel.ProviderCode);
        if (adapter is null)
            return;

        var orders = await SmartAlertReadRetry.RunAsync(
            () => adapter.FetchByOrderNumberAsync(channel.CompanyId, orderKey, cancellationToken), cancellationToken);
        var hasProductAutomations = automations.Any(a => a.Trigger is ISmartAlertProductTrigger or ISmartAlertStockTrigger);
        foreach (var source in orders)
        {
            var now = DateTime.UtcNow;
            var read = SmartAlertOrderMapper.Map(channel, source, now);
            if (read.Order.SourceOrderKey.Length == 0)
                continue;

            // Satırlar sitedeki ürünlere bağlanır: "seçtiğim ürünleri içeren siparişler" buna bakar. Satırın numarası sitede ürünün ya
            // da varyantın (Shopify) numarasıdır.
            var lineIds = read.Order.Lines.Select(l => l.ExternalProductId).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var known = await productReader.ResolveLinesAsync(channel, lineIds, cancellationToken);
            foreach (var line in read.Order.Lines)
                line.ProductId = line.ExternalProductId is { } id && known.TryGetValue(id, out var product) ? product.ProductId : null;

            var before = await orderRepository.SaveAsync(read.Order, cancellationToken);

            // Yeni sipariş ve iptal stoğu değiştirir; site ürün bildirimini her zaman göndermez, satırların ürünleri yeniden okunur.
            var wasCancelled = before?.StatusCode == SmartAlertCodes.OrderStatuses.Cancelled;
            var isCancelled = read.Order.StatusCode == SmartAlertCodes.OrderStatuses.Cancelled;
            if (hasProductAutomations && (before is null || wasCancelled != isCancelled) && lineIds.Count > 0)
            {
                var lookups = lineIds
                    .Select(id => SmartAlertProductReader.LineLookup(channel, id, known.GetValueOrDefault(id)))
                    .Distinct()
                    .Take(MaxOrderProducts)
                    .ToList();
                var changes = await productReader.ReadAsync(channel, lookups, cancellationToken);
                await evaluator.EvaluateProductsAsync(channel.CompanyId, automations, changes, cancellationToken);
            }

            // "Seçtiğim ürünleri içeren siparişler" satırın varyasyonuna da bakar (ürünün yalnız bazı varyasyonları seçiliyse).
            var items = await productReader.GetLineItemsAsync(read.Order.Lines, known, cancellationToken);
            var change = new SmartAlertOrderChange(
                before, read.Order, read.IsCancellation, read.Total, read.CurrencyCode, read.Phones, read.Emails, now, items);
            await evaluator.EvaluateOrderAsync(channel.CompanyId, automations, change, cancellationToken);
        }
    }

    /// <summary>
    /// Sitenin bütün ürün listesini okur ve okuma durumunu yazar. Uygulama açıksa bildirimi kaçan değişiklikler de otomasyonlara
    /// verilir; ilk okumada yalnız ürünler kaydedilir.
    /// </summary>
    private async Task SyncProductsAsync(SmartAlertChannel channel, CancellationToken cancellationToken)
    {
        SmartAlertProductSyncResult? result = null;
        string? error;
        if (!channel.IsReady)
        {
            error = $"{channel.Name} bağlantısı test edilmemiş ya da testi geçmemiş; Eklentiler sayfasından bağlantıyı test edin.";
        }
        else
        {
            try
            {
                result = await productReader.ReadAllAsync(channel, cancellationToken);
                error = null;
                logger.LogInformation("Akıllı Uyarılar: ürün listesi okundu ({Count}). CompanyId={CompanyId}", result.Count, channel.CompanyId);
            }
            catch (Exception ex)
            {
                // API kapanırken kesilen okuma sitenin hatası değildir; açılışta yeniden başlar.
                cancellationToken.ThrowIfCancellationRequested();
                logger.LogWarning(ex, "Akıllı Uyarılar: ürün listesi okunamadı. CompanyId={CompanyId}", channel.CompanyId);
                await WriteLogAsync($"{channel.Name} ürün listesi okunamadı (CompanyExtensionId={channel.CompanyExtensionId}): {ex.GetType().Name}: {ex.Message}");
                // Sağlayıcının hatası teknik ve çoğu zaman İngilizcedir; ekrana bizim mesajımız, nedeni günlüğe yazılır.
                error = $"{channel.Name} ürün listesi okunamadı. Biraz sonra Yenile'ye basın; sürerse Eklentiler sayfasından bağlantıyı test edin.";
            }
        }

        var source = await sourceRepository.GetSingleAsync(s => s.CompanyExtensionId == channel.CompanyExtensionId);
        if (source is not null)
        {
            var now = DateTime.UtcNow;
            source.LastProductError = error;
            source.ProductFailureCount = error is null ? 0 : source.ProductFailureCount + 1;
            if (error is null)
                source.LastProductSuccessDate = now;
            source.UpdatedDate = now;
            await sourceRepository.SaveChangesAsync();
        }

        if (result is null)
            return;

        if (result.RemovedIds.Count > 0)
        {
            var subjects = result.RemovedIds.Select(SmartAlertSubjects.Product)
                .Concat(result.RemovedVariantIds.Select(SmartAlertSubjects.Variant))
                .ToList();
            await evaluator.ResolveSubjectsAsync(channel.CompanyId, subjects, cancellationToken);
        }

        if (result.Changes.Count > 0 && await IsRunningAsync(channel.CompanyId, cancellationToken))
        {
            var automations = await automationReader.GetEnabledAsync(channel.CompanyId, cancellationToken);
            await evaluator.EvaluateProductsAsync(channel.CompanyId, automations, result.Changes, cancellationToken);
        }
    }

    /// <summary>Site şirketin izlediği siteyse bağlantısı; değilse null.</summary>
    private async Task<SmartAlertChannel?> GetWatchedChannelAsync(Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken)
    {
        var isWatched = await sourceRepository
            .GetWhere(s => s.CompanyId == companyId && s.CompanyExtensionId == companyExtensionId && s.IsEnabled, tracking: false)
            .AnyAsync(cancellationToken);
        if (!isWatched)
            return null;

        return (await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken))
            .FirstOrDefault(c => c.CompanyExtensionId == companyExtensionId);
    }

    /// <summary>Uygulama açık ve lisansı sürüyor mu.</summary>
    private async Task<bool> IsRunningAsync(Guid companyId, CancellationToken cancellationToken)
        => await settingRepository.GetWhere(s => s.CompanyId == companyId && s.IsEnabled, tracking: false).AnyAsync(cancellationToken)
           && !await serviceGate.IsStoppedAsync(companyId, AppCodes.SmartAlerts, cancellationToken);

    /// <summary>Okuma hatasının nedeni sistem günlüğüne (dbo.AppLogs) yazılır; yazılamaması işi durdurmaz.</summary>
    private async Task WriteLogAsync(string message)
    {
        try
        {
            await logService.LogWarningAsync(message, LogSource, "-", "-", "-", "-");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Akıllı Uyarılar: okuma hatası günlüğe yazılamadı.");
        }
    }
}
