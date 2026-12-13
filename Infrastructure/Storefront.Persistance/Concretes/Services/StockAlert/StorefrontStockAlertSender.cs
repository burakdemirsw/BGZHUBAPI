using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.DTOs.Billing;
using Application.Services;
using Application.Services.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.ProductAlert;
using Rules = Storefront.Persistance.Concretes.Services.ProductAlert.StorefrontProductAlertRules;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.ProductAlertStatuses;

namespace Storefront.Persistance.Concretes.Services.StockAlert;

/// <inheritdoc />
public class StorefrontStockAlertSender(
    IStorefrontRepository<StorefrontStockAlert> alertRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontProductService productService,
    ISubscriptionServiceGate subscriptionGate,
    IBackgroundJobService backgroundJobService,
    StorefrontProductAlertDispatcher<StorefrontStockAlert> dispatcher,
    ILogger<StorefrontStockAlertSender> logger) : IStorefrontStockAlertSender
{
    /// <summary>Bir çalışmada siteden okunan en fazla ürün; kalanlar sonraki çalışmada.</summary>
    private const int MaxProductsPerRun = 50;
    private const int MaxRowsPerRun = 500;

    private static readonly StorefrontStockAlertOptions Defaults = new();

    /// <inheritdoc />
    public async Task<int> SendForProductAsync(Guid companyExtensionId, string externalProductId, CancellationToken cancellationToken = default)
        => await IsSendingTimeAsync(cancellationToken)
            ? await ProcessAsync(
                alertRepository.GetWhere(a => a.CompanyExtensionId == companyExtensionId && a.ExternalProductId == externalProductId, tracking: false),
                cancellationToken)
            : 0;

    /// <inheritdoc />
    public async Task<int> SendDueAsync(CancellationToken cancellationToken = default)
    {
        if (!await IsSendingTimeAsync(cancellationToken))
            return 0;

        await dispatcher.CloseOldAsync(cancellationToken);
        return await ProcessAsync(alertRepository.GetWhere(_ => true, tracking: false), cancellationToken);
    }

    /// <summary>SMS'in gidebileceği saatler işin ayarındadır; dışında gelen ürünün haberini iş sabah gönderir.</summary>
    private async Task<bool> IsSendingTimeAsync(CancellationToken cancellationToken)
    {
        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.StorefrontStockAlert, Defaults, cancellationToken);
        var hour = StorefrontWorkingHours.ToTurkeyTime(DateTime.UtcNow).Hour;
        return hour >= settings.StartHour && hour < settings.EndHour;
    }

    private async Task<int> ProcessAsync(IQueryable<StorefrontStockAlert> candidates, CancellationToken cancellationToken)
    {
        var sent = 0;
        foreach (var due in await GetDueProductsAsync(candidates, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                sent += await ProcessProductAsync(due, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Stok haberi için ürün okunamadı, yeniden denenecek. Widget={WidgetId}, Product={ProductId}", due.WidgetId, due.ProductId);
                await dispatcher.PostponeAsync(due.CompanyExtensionId, due.ProductId, cancellationToken);
            }
        }

        return sent;
    }

    /// <summary>
    /// Beklenen, dizinde stokta görünen ve son bakıştan sonra güncellenmiş ürünler. Dizini hem sitenin ürün bildirimi (webhook)
    /// hem ürün taraması günceller; ikisi de buradan haber verilmesini sağlar.
    /// </summary>
    private async Task<List<DueProduct>> GetDueProductsAsync(IQueryable<StorefrontStockAlert> candidates, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var stopped = (await subscriptionGate.GetStoppedCompanyIdsAsync(AppCodes.StorefrontAssistant, cancellationToken)).ToList();
        var alerts = candidates.Where(
            a => a.StatusCode == Statuses.Waiting && a.ExpireDate > now && (a.NextTryDate == null || a.NextTryDate <= now) && !stopped.Contains(a.CompanyId));
        var widgets = widgetRepository.GetWhere(w => w.IsActive && w.IsStockAlertEnabled && w.StockAlertSmsCompanyExtensionId != null, tracking: false);
        var products = productRepository.GetWhere(p => p.IsActive, tracking: false);

        var rows = await (
                from a in alerts
                join w in widgets on new { a.CompanyId, a.CompanyExtensionId } equals new { w.CompanyId, w.CompanyExtensionId }
                join p in products on new { a.CompanyExtensionId, a.ExternalProductId } equals new { p.CompanyExtensionId, p.ExternalProductId }
                // Satılabilir stok kuralı StorefrontCatalogMapper.InStock ile aynıdır.
                where (a.CheckedDate == null || p.LastSyncedDate > a.CheckedDate) && (p.MaxVariantStock ?? p.TotalStock) > w.CriticalStock
                orderby a.CreatedDate
                select new DueProduct(w.Id, a.CompanyExtensionId, p.ExternalProductId, p.LastSyncedDate))
            .Take(MaxRowsPerRun)
            .ToListAsync(cancellationToken);

        return rows.Distinct().Take(MaxProductsPerRun).ToList();
    }

    /// <summary>Ürünü siteden okur; beklenen varyantı satılabilen ziyaretçilere SMS gönderir, diğerlerini bekletir.</summary>
    private async Task<int> ProcessProductAsync(DueProduct due, CancellationToken cancellationToken)
    {
        var widget = await widgetRepository.GetWhere(w => w.Id == due.WidgetId, tracking: false).FirstAsync(cancellationToken);
        if (await dispatcher.FindProviderCodeAsync(widget, cancellationToken) is not { } providerCode)
        {
            await dispatcher.PostponeAsync(due.CompanyExtensionId, due.ProductId, cancellationToken);
            return 0;
        }

        var product = await productService.GetProductAsync(widget, due.ProductId, cancellationToken);
        var available = product is { IsActive: true }
            ? product.ActiveVariants.Where(v => v.IsAvailable).Select(v => v.ExternalVariantId).ToHashSet(StringComparer.Ordinal)
            : [];

        var now = DateTime.UtcNow;
        var alerts = await alertRepository
            .GetWhere(a => a.CompanyExtensionId == widget.CompanyExtensionId && a.ExternalProductId == due.ProductId
                && a.StatusCode == Statuses.Waiting && (a.NextTryDate == null || a.NextTryDate <= now))
            .ToListAsync(cancellationToken);

        foreach (var alert in alerts.Where(a => !available.Contains(a.ExternalVariantId)))
        {
            alert.CheckedDate = due.SyncedDate;
            alert.UpdatedDate = now;
        }

        await alertRepository.SaveChangesAsync();

        var sent = 0;
        // Aynı kişi ürünün birkaç bedenini bekliyorsa tek SMS gider.
        foreach (var group in alerts.Where(a => available.Contains(a.ExternalVariantId)).GroupBy(a => a.Phone))
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<StorefrontStockAlert> waiting = [.. group];
            if (await dispatcher.SendAsync(widget, waiting, claimed => BuildMessage(widget, product!, claimed), providerCode, cancellationToken))
                sent++;
        }

        return sent;
    }

    /// <summary>"ornek.com: Beklediğiniz Saten Elbise (Siyah / M) yeniden stokta. https://ornek.com/saten-elbise"</summary>
    internal static string BuildMessage(StorefrontWidget widget, StorefrontCatalogProductModel product, IReadOnlyList<StorefrontStockAlert> alerts)
    {
        var labels = string.Join(", ", alerts.Select(a => a.VariantLabel).Where(l => !string.IsNullOrWhiteSpace(l)));
        var url = StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, widget.AllowedDomains);
        return $"{Rules.SiteName(widget)}: Beklediğiniz {Rules.SmsProductName(product.Name)}{(labels.Length > 0 ? $" ({labels})" : null)} yeniden stokta.{(url is null ? null : $" {url}")}";
    }

    /// <summary>Stoka girmiş görünen ürün; SyncedDate dizindeki son güncellemesidir.</summary>
    private sealed record DueProduct(Guid WidgetId, Guid CompanyExtensionId, string ProductId, DateTime SyncedDate);
}
