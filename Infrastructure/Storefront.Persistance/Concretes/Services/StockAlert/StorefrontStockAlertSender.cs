using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.ProductAlert;
using Rules = Storefront.Persistance.Concretes.Services.ProductAlert.StorefrontProductAlertRules;
using SmsTypes = Storefront.Domain.Constants.StorefrontCodes.SmsTypes;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.ProductAlertStatuses;

namespace Storefront.Persistance.Concretes.Services.StockAlert;

/// <inheritdoc />
public class StorefrontStockAlertSender(
    IStorefrontRepository<StorefrontStockAlert> alertRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontProductService productService,
    ISubscriptionServiceGate subscriptionGate,
    StorefrontProductAlertDispatcher<StorefrontStockAlert> dispatcher,
    ILogger<StorefrontStockAlertSender> logger) : IStorefrontStockAlertSender
{
    /// <summary>Bir çalışmada siteden okunan en fazla ürün; kalanlar sonraki çalışmada.</summary>
    private const int MaxProductsPerRun = 50;
    private const int MaxRowsPerRun = 500;

    /// <inheritdoc />
    public Task<int> SendForProductAsync(Guid companyExtensionId, string externalProductId, CancellationToken cancellationToken = default)
        => ProcessAsync(
            alertRepository.GetWhere(a => a.CompanyExtensionId == companyExtensionId && a.ExternalProductId == externalProductId, tracking: false),
            cancellationToken);

    /// <inheritdoc />
    public async Task<int> SendDueAsync(CancellationToken cancellationToken = default)
    {
        await dispatcher.CloseOldAsync(cancellationToken);
        return await ProcessAsync(alertRepository.GetWhere(_ => true, tracking: false), cancellationToken);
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
        var widgets = widgetRepository.GetWhere(w => w.IsActive && w.IsStockAlertEnabled, tracking: false);
        var products = productRepository.GetWhere(p => p.IsActive, tracking: false);

        var rows = await (
                from a in alerts
                join w in widgets on new { a.CompanyId, a.CompanyExtensionId } equals new { w.CompanyId, w.CompanyExtensionId }
                join p in products on new { a.CompanyExtensionId, a.ExternalProductId } equals new { p.CompanyExtensionId, p.ExternalProductId }
                // Kritik stok yalnız sohbetteki satışı sınırlar; haber siteye götürür, sitede 1 adet olması yeter. E-postalı kayıt her
                // zaman, numaralı kayıt SMS terminali seçiliyken gider (ayar sonradan değişse de istek kaydedildiği yoldan gider).
                where (a.CheckedDate == null || p.LastSyncedDate > a.CheckedDate) && (p.MaxVariantStock ?? p.TotalStock) > 0
                    && (a.Email != null || w.StockAlertSmsCompanyExtensionId != null)
                orderby a.CreatedDate
                select new DueProduct(w.Id, a.CompanyExtensionId, p.ExternalProductId, p.LastSyncedDate))
            .Take(MaxRowsPerRun)
            .ToListAsync(cancellationToken);

        return rows.Distinct().Take(MaxProductsPerRun).ToList();
    }

    /// <summary>
    /// Ürünü siteden okur; beklenen varyantı stokta olan ziyaretçilere haber (SMS ya da e-posta) gönderir, diğerlerini bekletir. SMS
    /// terminali kapalıysa numaralı kayıtlar bekler, e-postalılar gider.
    /// </summary>
    private async Task<int> ProcessProductAsync(DueProduct due, CancellationToken cancellationToken)
    {
        var widget = await widgetRepository.GetWhere(w => w.Id == due.WidgetId, tracking: false).FirstAsync(cancellationToken);
        var providerCode = await dispatcher.FindProviderCodeAsync(widget, cancellationToken);

        var now = DateTime.UtcNow;
        var alerts = await dispatcher.HoldUnsendableAsync(
            await alertRepository
                .GetWhere(a => a.CompanyExtensionId == widget.CompanyExtensionId && a.ExternalProductId == due.ProductId
                    && a.StatusCode == Statuses.Waiting && (a.NextTryDate == null || a.NextTryDate <= now))
                .ToListAsync(cancellationToken),
            providerCode, cancellationToken);
        if (alerts.Count == 0)
            return 0;

        var product = await productService.GetSiteProductAsync(widget, due.ProductId, cancellationToken);
        var available = product is { IsActive: true }
            ? product.ActiveVariants.Where(v => v.IsAvailable).Select(v => v.ExternalVariantId).ToHashSet(StringComparer.Ordinal)
            : [];

        foreach (var alert in alerts.Where(a => !available.Contains(a.ExternalVariantId)))
        {
            alert.CheckedDate = due.SyncedDate;
            alert.UpdatedDate = now;
        }

        await alertRepository.SaveChangesAsync();

        var sent = 0;
        // Aynı kişi ürünün birkaç bedenini bekliyorsa tek haber gider.
        foreach (var group in alerts.Where(a => available.Contains(a.ExternalVariantId)).GroupBy(a => (a.Phone, a.Email)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<StorefrontStockAlert> waiting = [.. group];
            if (await dispatcher.SendAsync(
                    widget, SmsTypes.StockAlert, waiting, claimed => BuildMessage(widget, product!, claimed), providerCode, cancellationToken))
                sent++;
        }

        return sent;
    }

    /// <summary>
    /// SMS: "ornek.com: Beklediğiniz Saten Elbise (Siyah / M) yeniden stokta. https://ornek.com/saten-elbise". E-posta aynı bilgiyi
    /// görselli ve düğmeli yazar.
    /// </summary>
    internal static StorefrontProductAlertMessage BuildMessage(
        StorefrontWidget widget, StorefrontCatalogProductModel product, IReadOnlyList<StorefrontStockAlert> alerts)
    {
        var labels = string.Join(", ", alerts.Select(a => a.VariantLabel).Where(l => !string.IsNullOrWhiteSpace(l)));
        var url = StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, widget.AllowedDomains);
        var site = Rules.SiteName(widget);
        var sms = $"{site}: Beklediğiniz {Rules.SmsProductName(product.Name)}{(labels.Length > 0 ? $" ({labels})" : null)} yeniden stokta.{(url is null ? null : $" {url}")}";
        var mail = new StorefrontProductAlertMail(
            site,
            $"{site}: Beklediğiniz ürün yeniden stokta",
            "Beklediğiniz ürün yeniden stokta",
            product.Name.Trim(),
            labels.Length > 0 ? $"Beklediğiniz seçenek: {labels}" : null,
            StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains),
            url);
        return new StorefrontProductAlertMessage(sms, mail);
    }

    /// <summary>Stoka girmiş görünen ürün; SyncedDate dizindeki son güncellemesidir.</summary>
    private sealed record DueProduct(Guid WidgetId, Guid CompanyExtensionId, string ProductId, DateTime SyncedDate);
}
