using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using Storefront.Application.DTOs.Catalog;

namespace SmartAlerts.Persistance.Concretes.Services.Webhook;

/// <summary>
/// Ticimax'in sipariş (<c>…/webhook/order/{token}</c>), yeni sipariş (<c>…/order-created/{token}</c>) ve ürün
/// (<c>…/product/{token}</c>) bildirimlerini Akıllı Uyarılar'a verir. Bildirim eklenti katmanında doğrulanmış ve kaydedilmiştir;
/// burada yalnız hangi siparişin / ürünün değiştiği okunur ve sıraya alınır, veri siteden okunur.
/// </summary>
public sealed class TicimaxSmartAlertWebhookHandler(
    ISmartAlertRepository<SmartAlertSetting> settingRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    SmartAlertWebhookQueue queue) : IExtensionWebhookHandler
{
    /// <inheritdoc />
    public string AppName => "Akıllı Uyarılar";

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Ticimax;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Resources { get; } =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated, ExtensionWebhookCodes.Resources.Product];

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        var isWatched = await sourceRepository
            .GetWhere(s => s.CompanyId == context.CompanyId && s.CompanyExtensionId == context.CompanyExtensionId && s.IsEnabled, tracking: false)
            .AnyAsync(cancellationToken);
        var isEnabled = isWatched && await settingRepository
            .GetWhere(s => s.CompanyId == context.CompanyId && s.IsEnabled, tracking: false)
            .AnyAsync(cancellationToken);
        if (!isEnabled)
            return ExtensionWebhookHandleResult.NotHandled("uygulama bu sitede açık değil.");

        if (string.Equals(context.Resource, ExtensionWebhookCodes.Resources.Product, System.StringComparison.OrdinalIgnoreCase))
            return EnqueueProducts(context);

        // Ticimax data'sı: Siparis { ID, SiparisDurumu, SiparisNo, ... } (sarmalı ya da sarmalsız). Sipariş önce kimliğiyle aranır.
        var orderKey = ExtensionWebhookData.FindText(context.Data, "ID", "SiparisID") ?? ExtensionWebhookData.FindText(context.Data, "SiparisNo");
        if (orderKey is null)
            return ExtensionWebhookHandleResult.NotHandled("bildirimde sipariş numarası bulunamadı.");

        queue.Enqueue(new SmartAlertNotice(SmartAlertNoticeKind.Order, context.CompanyId, context.CompanyExtensionId, orderKey));
        return ExtensionWebhookHandleResult.Handled("sipariş uyarı sırasına alındı.");
    }

    private ExtensionWebhookHandleResult EnqueueProducts(ExtensionWebhookContext context)
    {
        // Bildirim birden çok varyant taşıyabilir; aynı ürünün varyantları bir kez okunur.
        var lookups = ExtensionWebhookData.Records(context.Data).Select(ReadLookup).OfType<StorefrontProductLookup>().Distinct().ToList();
        if (lookups.Count == 0)
            return ExtensionWebhookHandleResult.NotHandled("bildirimde ürün numarası, stok kodu ya da barkod bulunamadı.");

        foreach (var lookup in lookups)
            queue.Enqueue(new SmartAlertNotice(SmartAlertNoticeKind.Product, context.CompanyId, context.CompanyExtensionId, Lookup: lookup));
        return ExtensionWebhookHandleResult.Handled(lookups.Count == 1 ? "ürün uyarı sırasına alındı." : $"{lookups.Count} ürün uyarı sırasına alındı.");
    }

    /// <summary>
    /// Ticimax'in ürün bildirimi belgelenmemiştir (E-Ticaret AI Asistanı'nın okuyucusuyla aynı kural). Stok bildirimi varyasyon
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
