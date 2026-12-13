using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Catalog.Webhook;

/// <summary>
/// Ticimax'in ürün bildirimini (<c>api/integrations/ticimax/webhook/product/{token}</c>) E-Ticaret AI Asistanı'nın ürün
/// dizinine verir. Bildirimdeki değerler dizine yazılmaz; yalnız hangi ürünün değiştiği okunur, ürün siteden alınır.
/// </summary>
public sealed class TicimaxStorefrontProductWebhookHandler(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontProductNoticeQueue queue) : IExtensionWebhookHandler
{
    /// <inheritdoc />
    public string AppName => "E-Ticaret AI Asistanı";

    /// <inheritdoc />
    public string ProviderCode => ExtensionWebhookCodes.Providers.Ticimax;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Resources { get; } = [ExtensionWebhookCodes.Resources.Product];

    /// <inheritdoc />
    public async Task<ExtensionWebhookHandleResult> HandleAsync(ExtensionWebhookContext context, CancellationToken cancellationToken = default)
    {
        // Bildirim birden çok varyant taşıyabilir; aynı ürünün varyantları bir kez okunur.
        var lookups = ExtensionWebhookData.Records(context.Data).Select(ReadLookup).OfType<StorefrontProductLookup>().Distinct().ToList();
        if (lookups.Count == 0)
            return ExtensionWebhookHandleResult.NotHandled("bildirimde ürün numarası, stok kodu ya da barkod bulunamadı.");

        var targets = await referenceRepository.GetCatalogTargetsAsync([ProviderCode], context.CompanyId, cancellationToken);
        var target = targets.FirstOrDefault(t => t.CompanyExtensionId == context.CompanyExtensionId);
        if (target is null)
            return ExtensionWebhookHandleResult.NotHandled("asistan bu sitede açık değil.");

        foreach (var lookup in lookups)
            queue.Enqueue(new StorefrontProductNotice(target, lookup));
        return ExtensionWebhookHandleResult.Handled(
            lookups.Count == 1 ? "ürün güncelleme sırasına alındı." : $"{lookups.Count} ürün güncelleme sırasına alındı.");
    }

    /// <summary>
    /// Ticimax'in ürün bildirimi belgelenmemiştir. Stok bildirimi varyasyon listesidir (<c>ID</c>, <c>UrunKartiID</c>,
    /// <c>StokAdedi</c>, fiyatlar, <c>Aktif</c>; stok kodu ve barkod yok); diğer işlemlerde alan adları ürün servisindekiler
    /// sayılır. Varyasyonda <c>ID</c> varyasyonun numarasıdır (ürün <c>UrunKartiID</c>'dedir), ürün kartında ise stok kodu ve
    /// barkod yoktur: bu yüzden <c>ID</c> en son okunur. <c>UrunID</c> Ticimax siparişlerinde varyasyon numarası olduğu için
    /// ürün numarası sayılmaz.
    /// </summary>
    internal static StorefrontProductLookup? ReadLookup(JsonObject? data)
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
