using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Nodes;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using Storefront.Application.DTOs.Catalog;

namespace SmartAlerts.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Shopify'ın sipariş (<c>…/shopify/webhook/order/{token}</c>: orders/updated, orders/cancelled; <c>…/order-created/…</c>:
/// orders/create), ürün (<c>…/product/…</c>: products/create, products/update) ve stok (<c>…/stock/…</c>: inventory_levels/update)
/// bildirimlerini Otomasyonlar'a verir. Adresler firma siteyi seçince Shopify'a API'den kaydedilir (<c>ShopifyWebhookSubscriber</c>).
/// Shopify gövdeye kaydın kendisini sarmalsız koyar: sipariş <c>{ id, name, order_number, … }</c>, ürün <c>{ id, variants, … }</c>, stok
/// <c>{ inventory_item_id, location_id, available }</c>. Stok bildirimi ürünü göstermez; ürün stok kaydından bulunur.
/// </summary>
public sealed class ShopifySmartAlertWebhookHandler(
    ISmartAlertRepository<SmartAlertSetting> settingRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    SmartAlertWebhookQueue queue) : SmartAlertWebhookHandlerBase(settingRepository, sourceRepository, queue)
{
    /// <summary>Otomasyonlar'ın Shopify'a kaydettirdiği bildirim türleri.</summary>
    public static readonly IReadOnlyCollection<string> SubscribedResources =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated, ExtensionWebhookCodes.Resources.Product, ExtensionWebhookCodes.Resources.Stock];

    /// <inheritdoc />
    public override string ProviderCode => ExtensionWebhookCodes.Providers.Shopify;

    /// <inheritdoc />
    public override IReadOnlyCollection<string> Resources => SubscribedResources;

    /// <inheritdoc />
    protected override ExtensionWebhookHandleResult Read(ExtensionWebhookContext context)
    {
        if (Is(context, ExtensionWebhookCodes.Resources.Stock))
            return EnqueueProducts(context, [Lookup(StorefrontProductLookupKind.InventoryItemId, context.Data, "inventory_item_id")]);

        if (Is(context, ExtensionWebhookCodes.Resources.Product))
            return EnqueueProducts(context, [Lookup(StorefrontProductLookupKind.ProductId, context.Data, "id")]);

        // Sipariş kimliğiyle okunur: numara (#1001) mağazanın ayarına göre önek / sonek alabilir, kimlik değişmez.
        return EnqueueOrder(context, NumericId(context.Data, "id"));
    }

    private static StorefrontProductLookup? Lookup(StorefrontProductLookupKind kind, JsonObject? data, string field)
        => NumericId(data, field) is { } id ? new StorefrontProductLookup(kind, id) : null;

    /// <summary>Kökteki sayısal kimlik; Shopify kimlikleri sayıdır (gövdedeki <c>admin_graphql_api_id</c> aynı numarayı taşır).</summary>
    private static string? NumericId(JsonObject? data, string field)
        => data?[field] is JsonValue value
           && (value.TryGetValue<long>(out var number) || (value.TryGetValue<string>(out var text)
               && long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number)))
           && number > 0
            ? number.ToString(CultureInfo.InvariantCulture)
            : null;

    private static bool Is(ExtensionWebhookContext context, string resource)
        => string.Equals(context.Resource, resource, StringComparison.OrdinalIgnoreCase);
}
