using System;
using System.Collections.Generic;
using System.Linq;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using Storefront.Application.DTOs.Catalog;

namespace SmartAlerts.Persistance.Concretes.Services.Webhook;

/// <summary>
/// ikas'ın sipariş (<c>…/ikas/webhook/order/{token}</c>: store/order/updated; <c>…/order-created/…</c>: store/order/created), ürün
/// (<c>…/product/…</c>: store/product/…)
/// ve stok (<c>…/stock/…</c>: store/stock/…) bildirimlerini Akıllı Uyarılar'a verir. Adresler firma siteyi seçince ikas'a API'den
/// kaydedilir (<c>IkasWebhookSubscriber</c>). ikas gövdenin <c>data</c>'sına kaydın kendisini JSON metni olarak koyar
/// (<c>WebhookRequestReader</c> açar): sipariş <c>{ id, orderNumber, … }</c>, ürün <c>{ id, … }</c>, stok <c>{ productId, variantId, … }</c>.
/// </summary>
public sealed class IkasSmartAlertWebhookHandler(
    ISmartAlertRepository<SmartAlertSetting> settingRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    SmartAlertWebhookQueue queue) : SmartAlertWebhookHandlerBase(settingRepository, sourceRepository, queue)
{
    /// <summary>Akıllı Uyarılar'ın ikas'a kaydettirdiği bildirim türleri.</summary>
    public static readonly IReadOnlyCollection<string> SubscribedResources =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated, ExtensionWebhookCodes.Resources.Product, ExtensionWebhookCodes.Resources.Stock];

    /// <inheritdoc />
    public override string ProviderCode => ExtensionWebhookCodes.Providers.Ikas;

    /// <inheritdoc />
    public override IReadOnlyCollection<string> Resources => SubscribedResources;

    /// <inheritdoc />
    protected override ExtensionWebhookHandleResult Read(ExtensionWebhookContext context)
    {
        if (Is(context, ExtensionWebhookCodes.Resources.Product) || Is(context, ExtensionWebhookCodes.Resources.Stock))
            return EnqueueProducts(context, IkasWebhookData.ProductIds(context.Resource, context.Data)
                .Select(id => new StorefrontProductLookup(StorefrontProductLookupKind.ProductId, id)));

        // Önce numara: sipariş okuyucusu numarayla da kimlikle de bulur, numara bildirim kaydında okunur.
        return EnqueueOrder(context, IkasWebhookData.OrderNumber(context.Data) ?? IkasWebhookData.OrderId(context.Data));
    }

    private static bool Is(ExtensionWebhookContext context, string resource)
        => string.Equals(context.Resource, resource, StringComparison.OrdinalIgnoreCase);
}
