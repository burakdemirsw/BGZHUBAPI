using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using Storefront.Application.DTOs.Catalog;

namespace SmartAlerts.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Sitenin sipariş ve ürün bildirimlerini Akıllı Uyarılar'a veren işleyicilerin ortak kısmı. Bildirim eklenti katmanında
/// doğrulanmış ve kaydedilmiştir; burada uygulamanın bu sitede açık olduğuna bakılır, sitenin gövdesinden yalnız hangi siparişin /
/// ürünün değiştiği okunur (<see cref="Read"/>) ve sıraya alınır. Veri siteden okunur.
/// </summary>
public abstract class SmartAlertWebhookHandlerBase(
    ISmartAlertRepository<SmartAlertSetting> settingRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    SmartAlertWebhookQueue queue) : IExtensionWebhookHandler
{
    /// <inheritdoc />
    public string AppName => "Akıllı Uyarılar";

    /// <inheritdoc />
    public abstract string ProviderCode { get; }

    /// <inheritdoc />
    public abstract IReadOnlyCollection<string> Resources { get; }

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        var isWatched = await sourceRepository
            .GetWhere(s => s.CompanyId == context.CompanyId && s.CompanyExtensionId == context.CompanyExtensionId && s.IsEnabled, tracking: false)
            .AnyAsync(cancellationToken);
        var isEnabled = isWatched && await settingRepository
            .GetWhere(s => s.CompanyId == context.CompanyId && s.IsEnabled, tracking: false)
            .AnyAsync(cancellationToken);
        return isEnabled ? Read(context) : ExtensionWebhookHandleResult.NotHandled("uygulama bu sitede açık değil.");
    }

    /// <summary>Gövdeden değişen siparişi ya da ürünleri okur ve <see cref="EnqueueOrder"/> / <see cref="EnqueueProducts"/> ile sıraya alır.</summary>
    protected abstract ExtensionWebhookHandleResult Read(ExtensionWebhookContext context);

    /// <param name="orderKey">Siparişin numarası ya da sitedeki kimliği (sipariş okuyucusu ikisini de tanır).</param>
    protected ExtensionWebhookHandleResult EnqueueOrder(ExtensionWebhookContext context, string? orderKey)
    {
        if (string.IsNullOrWhiteSpace(orderKey))
            return ExtensionWebhookHandleResult.NotHandled("bildirimde sipariş numarası bulunamadı.");

        queue.Enqueue(new SmartAlertNotice(SmartAlertNoticeKind.Order, context.CompanyId, context.CompanyExtensionId, orderKey.Trim()));
        return ExtensionWebhookHandleResult.Handled("sipariş uyarı sırasına alındı.");
    }

    /// <summary>Bildirim birden çok varyant taşıyabilir; aynı ürünün varyantları bir kez okunur.</summary>
    protected ExtensionWebhookHandleResult EnqueueProducts(ExtensionWebhookContext context, IEnumerable<StorefrontProductLookup?> lookups)
    {
        var distinct = lookups.OfType<StorefrontProductLookup>().Distinct().ToList();
        if (distinct.Count == 0)
            return ExtensionWebhookHandleResult.NotHandled("bildirimde ürün numarası, stok kodu ya da barkod bulunamadı.");

        foreach (var lookup in distinct)
            queue.Enqueue(new SmartAlertNotice(SmartAlertNoticeKind.Product, context.CompanyId, context.CompanyExtensionId, Lookup: lookup));
        return ExtensionWebhookHandleResult.Handled(distinct.Count == 1 ? "ürün uyarı sırasına alındı." : $"{distinct.Count} ürün uyarı sırasına alındı.");
    }
}
