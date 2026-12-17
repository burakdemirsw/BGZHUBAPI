using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using Storefront.Application.DTOs.Catalog;

namespace SmartAlerts.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Ticimax'in sipariş (<c>…/webhook/order/{token}</c>), yeni sipariş (<c>…/order-created/{token}</c>) ve ürün
/// (<c>…/product/{token}</c>) bildirimlerini Akıllı Uyarılar'a verir. Adresleri firma Ticimax panelinin Webhook ekranına girer.
/// </summary>
public sealed class TicimaxSmartAlertWebhookHandler(
    ISmartAlertRepository<SmartAlertSetting> settingRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    SmartAlertWebhookQueue queue) : SmartAlertWebhookHandlerBase(settingRepository, sourceRepository, queue)
{
    /// <inheritdoc />
    public override string ProviderCode => ExtensionWebhookCodes.Providers.Ticimax;

    /// <inheritdoc />
    public override IReadOnlyCollection<string> Resources { get; } =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated, ExtensionWebhookCodes.Resources.Product];

    /// <inheritdoc />
    protected override ExtensionWebhookHandleResult Read(ExtensionWebhookContext context)
    {
        if (string.Equals(context.Resource, ExtensionWebhookCodes.Resources.Product, System.StringComparison.OrdinalIgnoreCase))
            return EnqueueProducts(context, ExtensionWebhookData.Records(context.Data).Select(ReadLookup));

        // Ticimax data'sı: Siparis { ID, SiparisDurumu, SiparisNo, ... } (sarmalı ya da sarmalsız). Sipariş önce kimliğiyle aranır.
        return EnqueueOrder(context, ExtensionWebhookData.FindText(context.Data, "ID", "SiparisID") ?? ExtensionWebhookData.FindText(context.Data, "SiparisNo"));
    }

    /// <summary>
    /// Ticimax'in ürün bildirimi belgelenmemiştir (Web Sitesi AI Asistanı'nın okuyucusuyla aynı kural). Stok bildirimi varyasyon
    /// listesidir: ürün <c>UrunKartiID</c>'dedir, <c>ID</c> varyasyonun numarasıdır; bu yüzden <c>ID</c> en son okunur.
    /// </summary>
    private static StorefrontProductLookup? ReadLookup(JsonObject? data)
    {
        if (ReadProductId(data, "UrunKartiID") is { } cardId)
            return new StorefrontProductLookup(StorefrontProductLookupKind.ProductId, cardId);
        if (ExtensionWebhookData.FindText(data, "StokKodu") is { } stockCode)
            return new StorefrontProductLookup(StorefrontProductLookupKind.StockCode, stockCode);
        if (ExtensionWebhookData.FindText(data, "Barkod") is { } barcode)
            return new StorefrontProductLookup(StorefrontProductLookupKind.Barcode, barcode);
        return ReadProductId(data, "ID") is { } id ? new StorefrontProductLookup(StorefrontProductLookupKind.ProductId, id) : null;
    }

    private static string? ReadProductId(JsonObject? data, string field)
        => int.TryParse(ExtensionWebhookData.FindText(data, field), NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? id.ToString(CultureInfo.InvariantCulture)
            : null;
}
