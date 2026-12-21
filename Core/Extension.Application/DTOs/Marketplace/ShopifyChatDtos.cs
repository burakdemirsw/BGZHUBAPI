using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Extension.Application.DTOs.Marketplace;

// ══════════════════════════════════════════════════════════════
// AI Sohbet'in Shopify işleri (IShopifyChatService, IShopifyAdminApiService)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// Sohbette gösterilen sipariş: liste ve detay araçları aynı biçimi döner, ekrandaki kart ve Excel bu kayıttan çizilir.
/// Tutarlar mağazanın para birimindedir.
/// </summary>
/// <param name="Name">Müşterinin gördüğü numara, ör. #1001.</param>
/// <param name="Total">Siparişin ilk toplamı; <paramref name="CurrentTotal"/> iade ve düzenlemelerden sonraki toplamdır.</param>
public sealed record ShopifyChatOrder(
    string Id,
    string? Name,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? CancelledAt,
    string? CancelReason,
    string? FinancialStatus,
    string? FulfillmentStatus,
    decimal? Total,
    decimal? CurrentTotal,
    decimal? Subtotal,
    decimal? ShippingTotal,
    decimal? TaxTotal,
    decimal? DiscountTotal,
    decimal? RefundedTotal,
    string? Currency,
    string? CustomerName,
    string? Email,
    string? Phone,
    string? SalesChannel,
    string? ShippingMethod,
    List<string>? PaymentMethods,
    List<string>? DiscountCodes,
    List<string>? Tags,
    string? Note,
    string? CargoCompany,
    string? TrackingNumber,
    string? TrackingUrl,
    ShopifyChatOrderAddress? ShippingAddress,
    ShopifyChatOrderAddress? BillingAddress,
    List<ShopifyChatOrderLine> Items,
    List<ShopifyChatFulfillment> Fulfillments);

public sealed record ShopifyChatOrderAddress(
    string? FullName,
    string? Company,
    string? Address,
    string? District,
    string? City,
    string? PostalCode,
    string? CountryCode,
    string? Phone);

/// <param name="Quantity">Sipariş edilen adet; <paramref name="CurrentQuantity"/> iade / çıkarılanlardan sonra kalan.</param>
/// <param name="UnitPrice">Müşterinin ödediği (indirimli) birim fiyat.</param>
public sealed record ShopifyChatOrderLine(
    string? Name,
    string? Variant,
    string? Sku,
    string? Barcode,
    int Quantity,
    int? CurrentQuantity,
    decimal? UnitPrice,
    decimal? OriginalUnitPrice);

/// <summary>Siparişin gönderisi (Shopify "fulfillment"). Number sipariş içindeki sırasıdır, araçlarda gönderiyi seçmek için kullanılır.</summary>
/// <param name="Status">Gönderi kaydının durumu (SUCCESS, CANCELLED…); <paramref name="DeliveryStatus"/> kargodaki son durumudur.</param>
public sealed record ShopifyChatFulfillment(
    int Number,
    string Id,
    string? Status,
    string? DeliveryStatus,
    DateTimeOffset? CreatedAt,
    string? CargoCompany,
    string? TrackingNumber,
    string? TrackingUrl);

/// <param name="TotalCount">Filtreye uyan bütün siparişler; Shopify sayamadıysa null.</param>
/// <param name="IsCountAtLeast">true ise sayı alt sınırdır (çok büyük listede Shopify tam saymaz).</param>
public sealed record ShopifyChatOrderPage(
    bool HasNextPage,
    string? EndCursor,
    int? TotalCount,
    bool IsCountAtLeast,
    List<ShopifyChatOrder> Orders);

/// <summary>Shopify'daki depo / mağaza (location).</summary>
public sealed record ShopifyLocationResponse(string Id, string Name, string? City, bool IsActive, bool FulfillsOnlineOrders);

/// <summary>
/// Stoğu değişecek varyant. Quantity eklenecek miktar değil, depodaki yeni satılabilir stoktur.
/// </summary>
/// <param name="Code">Barkod ya da ürün kodu (SKU); tek varyantla eşleşmelidir.</param>
/// <param name="LocationId">Depo; varyant tek depoda tutuluyorsa boş bırakılabilir.</param>
public sealed record ShopifyStockChangeItem(string? Code = null, decimal? Quantity = null, string? LocationId = null);

public sealed record ShopifyStockChangeRequest(List<ShopifyStockChangeItem>? Items = null);

public sealed record ShopifyStockChangeResult(
    string ProductName,
    string? Variant,
    string? Sku,
    string Code,
    string? LocationName,
    int PreviousQuantity,
    int NewQuantity);

/// <summary>
/// Fiyatı değişecek varyant. Price müşterinin ödediği fiyattır; CompareAtPrice indirimden önceki, sitede üstü çizili görünen
/// fiyattır. Verilmeyen alan mevcut değerinde kalır.
/// </summary>
public sealed record ShopifyPriceChangeItem(
    string? Code = null,
    decimal? Price = null,
    decimal? CompareAtPrice = null,
    bool RemoveCompareAtPrice = false);

public sealed record ShopifyPriceChangeRequest(List<ShopifyPriceChangeItem>? Items = null);

public sealed record ShopifyPriceChangeResult(
    string ProductName,
    string? Variant,
    string? Sku,
    string Code,
    string? Currency,
    decimal? PreviousPrice,
    decimal? PreviousCompareAtPrice,
    decimal? NewPrice,
    decimal? NewCompareAtPrice);

/// <summary>Siparişin gönderilmeyi bekleyen bütün ürünlerini kargoya verir.</summary>
public sealed record ShopifyFulfillOrderRequest(
    string? OrderNumber = null,
    string? CargoCompany = null,
    string? TrackingNumber = null,
    string? TrackingLink = null,
    bool NotifyCustomer = false);

/// <summary>
/// Var olan gönderinin takip bilgisini ve / veya kargodaki durumunu değiştirir. Siparişte tek gönderi varsa FulfillmentNumber
/// boş bırakılabilir.
/// </summary>
/// <param name="Status">Kargodaki yeni durum (Shopify FulfillmentEventStatus, ör. IN_TRANSIT, DELIVERED).</param>
public sealed record ShopifyUpdateFulfillmentRequest(
    string? OrderNumber = null,
    int? FulfillmentNumber = null,
    string? Status = null,
    string? CargoCompany = null,
    string? TrackingNumber = null,
    string? TrackingLink = null,
    bool NotifyCustomer = false);

/// <summary>Gönderi işleminden sonra siparişin yeniden okunan hâli.</summary>
public sealed record ShopifyFulfillmentResult(
    string OrderNumber,
    string? FulfillmentStatus,
    List<ShopifyChatFulfillment> Fulfillments);

/// <summary>Satış özeti için okunan sipariş: yalnız toplamaya gereken alanlar.</summary>
public sealed record ShopifySalesOrder(
    string Id,
    string? Name,
    DateTimeOffset? CreatedAt,
    bool IsCancelled,
    bool IsTest,
    string? FinancialStatus,
    string? FulfillmentStatus,
    string? SalesChannel,
    string? ShippingMethod,
    IReadOnlyList<string> PaymentMethods,
    IReadOnlyList<string> DiscountCodes,
    IReadOnlyList<string> Tags,
    string? Currency,
    decimal Total,
    decimal CurrentTotal,
    decimal ShippingTotal,
    decimal TaxTotal,
    IReadOnlyList<ShopifySalesOrderLine> Lines);

public sealed record ShopifySalesOrderLine(string? Name, string? Sku, int Quantity);

/// <param name="IncompleteReason">Dolu ise dönemin bütün siparişleri okunamadı; toplamlar okunanlarındır.</param>
public sealed record ShopifySalesScanResult(int OrderCount, string? IncompleteReason);

/// <summary>AI Sohbet'in Shopify yönetim API'sine yazdığı sorgu / değişiklik. Variables JSON nesnesi ya da onun metnidir.</summary>
public sealed record ShopifyAdminApiRequest(string? Query = null, JsonElement? Variables = null);

/// <param name="Type">query (okuma) ya da mutation (değişiklik).</param>
public sealed record ShopifyAdminApiOperation(string Name, string Type, string? Description);
