using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Extension.Application.DTOs.Webhook;
using Extension.Domain.Entities;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Repositories;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Catalog.Webhook;

/// <summary>
/// Ticimax'in ürün bildirimini (<c>api/integrations/ticimax/webhook/product/{token}</c>) Web Sitesi AI Asistanı'nın ürün
/// dizinine verir. Bildirimdeki değerler dizine yazılmaz; yalnız hangi ürünün değiştiği okunur, ürün siteden alınır.
/// </summary>
public sealed class TicimaxStorefrontProductWebhookHandler(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontProductNoticeQueue queue) : StorefrontProductWebhookHandlerBase(referenceRepository, queue)
{
    /// <inheritdoc />
    public override string ProviderCode => ExtensionWebhookCodes.Providers.Ticimax;

    /// <inheritdoc />
    public override IReadOnlyCollection<string> Resources { get; } = [ExtensionWebhookCodes.Resources.Product];

    /// <inheritdoc />
    protected override IEnumerable<StorefrontProductLookup?> ReadLookups(ExtensionWebhookContext context)
        => ExtensionWebhookData.Records(context.Data).Select(ReadLookup);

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
