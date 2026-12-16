using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using Storefront.Application.DTOs.Catalog;

namespace SmartAlerts.Persistance.Concretes.Services.Webhook;

/// <summary>
/// ikas'ın sipariş (<c>…/ikas/webhook/order/{token}</c>: store/order/created + updated), ürün (<c>…/product/…</c>: store/product/…)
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
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.Product, ExtensionWebhookCodes.Resources.Stock];

    /// <inheritdoc />
    public override string ProviderCode => ExtensionWebhookCodes.Providers.Ikas;

    /// <inheritdoc />
    public override IReadOnlyCollection<string> Resources => SubscribedResources;

    /// <inheritdoc />
    protected override ExtensionWebhookHandleResult Read(ExtensionWebhookContext context)
    {
        var records = ExtensionWebhookData.Records(context.Data);
        if (Is(context, ExtensionWebhookCodes.Resources.Product))
            return EnqueueProducts(context, records.Select(r => Lookup(r, "id")));
        if (Is(context, ExtensionWebhookCodes.Resources.Stock))
            return EnqueueProducts(context, records.Select(r => Lookup(r, "productId")));

        // Önce numara: sipariş okuyucusu numarayla da kimlikle de bulur, numara bildirim kaydında okunur.
        return EnqueueOrder(context, ExtensionWebhookData.FindText(context.Data, "orderNumber") ?? ExtensionWebhookData.FindText(context.Data, "id"));
    }

    private static bool Is(ExtensionWebhookContext context, string resource)
        => string.Equals(context.Resource, resource, StringComparison.OrdinalIgnoreCase);

    /// <summary>ikas ürün numarası GUID'dir; GUID olmayan değerle ürün aranmaz.</summary>
    private static StorefrontProductLookup? Lookup(JsonObject record, string field)
        => ExtensionWebhookData.FindText(record, field) is { } id && Guid.TryParse(id, out _)
            ? new StorefrontProductLookup(StorefrontProductLookupKind.ProductId, id)
            : null;
}
