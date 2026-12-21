namespace Storefront.Application.DTOs.Catalog;

/// <summary>Sitenin ürün bildiriminde ürünü gösteren bilgi.</summary>
public enum StorefrontProductLookupKind
{
    /// <summary>Ürünün sitedeki numarası (StorefrontCatalogProducts.ExternalProductId).</summary>
    ProductId,

    /// <summary>Varyantın stok kodu.</summary>
    StockCode,

    /// <summary>Varyantın barkodu.</summary>
    Barcode,

    /// <summary>
    /// Varyantın sitedeki numarası (Shopify: siparişin satırı ürünü değil varyantı gösterir). Varyantı ayrı numarayla okunamayan site
    /// null döner.
    /// </summary>
    VariantId,

    /// <summary>
    /// Varyantın stok kaydının numarası (Shopify <c>inventory_levels/update</c> bildirimi yalnız bunu taşır). Stok kaydı ayrı olmayan
    /// site null döner.
    /// </summary>
    InventoryItemId,
}

/// <summary>Bildirimdeki ürün; aynı ürünün art arda gelen bildirimleri bu bilgiyle tek işe iner.</summary>
public sealed record StorefrontProductLookup(StorefrontProductLookupKind Kind, string Value);

/// <summary>Ürün dizininde yenilenecek ürün (sitenin ürün bildiriminden).</summary>
public sealed record StorefrontProductNotice(StorefrontCatalogTarget Target, StorefrontProductLookup Lookup);

/// <summary>Sıradan alınan bildirim; <see cref="Attempt"/> daha önce başarısız olan deneme sayısıdır.</summary>
public sealed record StorefrontProductNoticeWork(StorefrontProductNotice Notice, int Attempt);

/// <summary>Bildirilen ürünün yenilenmesi; <see cref="UpdatedProductId"/> yalnız dizine yeni bilgisi yazılan ürünün numarasıdır.</summary>
public sealed record StorefrontProductRefreshResult(bool IsDone, string? UpdatedProductId = null);
