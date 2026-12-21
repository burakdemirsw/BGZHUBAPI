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

namespace Storefront.Persistance.Concretes.Services.PriceAlert;

/// <inheritdoc />
public class StorefrontPriceAlertSender(
    IStorefrontRepository<StorefrontPriceAlert> alertRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCatalogProduct> productRepository,
    IStorefrontProductService productService,
    ISubscriptionServiceGate subscriptionGate,
    StorefrontProductAlertDispatcher<StorefrontPriceAlert> dispatcher,
    ILogger<StorefrontPriceAlertSender> logger) : IStorefrontPriceAlertSender
{
    /// <summary>Bir çalışmada siteden okunan en fazla ürün; kalanlar sonraki çalışmada.</summary>
    private const int MaxProductsPerRun = 50;
    private const int MaxRowsPerRun = 500;

    /// <inheritdoc />
    public async Task<int> SendDueAsync(int minDropPercent, CancellationToken cancellationToken = default)
    {
        await dispatcher.CloseOldAsync(cancellationToken);

        var sent = 0;
        foreach (var due in await GetDueProductsAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                sent += await ProcessProductAsync(due, minDropPercent, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Fiyat haberi için ürün okunamadı, yeniden denenecek. Widget={WidgetId}, Product={ProductId}", due.WidgetId, due.ProductId);
                await dispatcher.PostponeAsync(due.CompanyExtensionId, due.ProductId, cancellationToken);
            }
        }

        return sent;
    }

    /// <summary>
    /// Fiyatı beklenen, dizinde daha ucuz görünen ve son bakıştan sonra güncellenmiş ürünler. Dizini hem sitenin ürün bildirimi
    /// (webhook) hem ürün taraması günceller; ikisi de buradan haber verilmesini sağlar.
    /// </summary>
    private async Task<List<DueProduct>> GetDueProductsAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var stopped = (await subscriptionGate.GetStoppedCompanyIdsAsync(AppCodes.StorefrontAssistant, cancellationToken)).ToList();
        var alerts = alertRepository.GetWhere(
            a => a.StatusCode == Statuses.Waiting && (a.NextTryDate == null || a.NextTryDate <= now) && !stopped.Contains(a.CompanyId), tracking: false);
        var widgets = widgetRepository.GetWhere(w => w.IsActive && w.IsPriceAlertEnabled, tracking: false);
        var products = productRepository.GetWhere(p => p.IsActive, tracking: false);

        var rows = await (
                from a in alerts
                join w in widgets on new { a.CompanyId, a.CompanyExtensionId } equals new { w.CompanyId, w.CompanyExtensionId }
                join p in products on new { a.CompanyExtensionId, a.ExternalProductId } equals new { p.CompanyExtensionId, p.ExternalProductId }
                // Dizindeki fiyat yalnız ön elemedir; haber siteden okunan fiyatla verilir. E-postalı kayıt her zaman, numaralı kayıt SMS
                // terminali seçiliyken gider.
                where (a.CheckedDate == null || p.LastSyncedDate > a.CheckedDate) && p.MinPrice < a.BasePrice
                    && (a.Email != null || w.StockAlertSmsCompanyExtensionId != null)
                orderby a.CreatedDate
                select new DueProduct(w.Id, a.CompanyExtensionId, p.ExternalProductId, p.LastSyncedDate))
            .Take(MaxRowsPerRun)
            .ToListAsync(cancellationToken);

        return rows.Distinct().Take(MaxProductsPerRun).ToList();
    }

    /// <summary>
    /// Ürünü siteden okur; fiyatı beklediğinden ucuz olan ziyaretçilere haber (SMS ya da e-posta) gönderir, diğerlerini bekletir. SMS
    /// terminali kapalıysa numaralı kayıtlar bekler, e-postalılar gider.
    /// </summary>
    private async Task<int> ProcessProductAsync(DueProduct due, int minDropPercent, CancellationToken cancellationToken)
    {
        var widget = await widgetRepository.GetWhere(w => w.Id == due.WidgetId, tracking: false).FirstAsync(cancellationToken);
        var providerCode = await dispatcher.FindProviderCodeAsync(widget, cancellationToken);

        var now = DateTime.UtcNow;
        var alerts = await dispatcher.HoldUnsendableAsync(
            await alertRepository
                .GetWhere(a => a.CompanyExtensionId == due.CompanyExtensionId && a.ExternalProductId == due.ProductId
                    && a.StatusCode == Statuses.Waiting && (a.NextTryDate == null || a.NextTryDate <= now))
                .ToListAsync(cancellationToken),
            providerCode, cancellationToken);
        if (alerts.Count == 0)
            return 0;

        var product = await productService.GetProductAsync(widget, due.ProductId, cancellationToken);
        var price = product is null ? null : StorefrontPriceRules.Current(product);

        var dropped = alerts
            .Where(a => price is not null && StorefrontPriceRules.IsDropped(a.BasePrice, a.CurrencyCode, price, minDropPercent))
            .ToList();
        foreach (var alert in alerts.Except(dropped))
        {
            alert.CheckedDate = due.SyncedDate;
            alert.UpdatedDate = now;
        }

        await alertRepository.SaveChangesAsync();

        var sent = 0;
        foreach (var alert in dropped)
        {
            cancellationToken.ThrowIfCancellationRequested();
            alert.SentPrice = price!.Amount;
            if (await dispatcher.SendAsync(
                    widget, SmsTypes.PriceAlert, [alert], _ => BuildMessage(widget, product!, price), providerCode, cancellationToken))
                sent++;
        }

        return sent;
    }

    /// <summary>
    /// SMS: "ornek.com: Takip ettiğiniz Saten Elbise ürününün fiyatı düştü: 999,90 TL. https://ornek.com/saten-elbise". E-posta aynı
    /// bilgiyi görselli ve düğmeli yazar. Eski fiyat yazılmaz: sitenin indirimden önceki fiyatı olarak gösterdiği tutarla çelişebilir.
    /// </summary>
    internal static StorefrontProductAlertMessage BuildMessage(StorefrontWidget widget, StorefrontCatalogProductModel product, StorefrontProductPrice price)
    {
        var url = StorefrontDomainRules.ResolveSiteUrl(product.ProductUrl, widget.AllowedDomains);
        var site = Rules.SiteName(widget);
        var priceText = Rules.PriceText(price.Amount, price.CurrencyCode);
        var sms = $"{site}: Takip ettiğiniz {Rules.SmsProductName(product.Name)} ürününün fiyatı düştü: {priceText}.{(url is null ? null : $" {url}")}";
        var mail = new StorefrontProductAlertMail(
            site,
            $"{site}: Takip ettiğiniz ürünün fiyatı düştü",
            "Takip ettiğiniz ürünün fiyatı düştü",
            product.Name.Trim(),
            $"Yeni fiyatı: {priceText}",
            StorefrontDomainRules.ResolveSiteUrl(product.ImageUrl, widget.AllowedDomains),
            url);
        return new StorefrontProductAlertMessage(sms, mail);
    }

    /// <summary>Ucuzlamış görünen ürün; SyncedDate dizindeki son güncellemesidir.</summary>
    private sealed record DueProduct(Guid WidgetId, Guid CompanyExtensionId, string ProductId, DateTime SyncedDate);
}
