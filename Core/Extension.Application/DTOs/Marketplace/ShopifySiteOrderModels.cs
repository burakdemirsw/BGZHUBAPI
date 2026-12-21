using System;
using System.Collections.Generic;
using System.Linq;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Shopify siparişinin müşteriye gösterilen ve iptalde gereken hâli. Number: müşterinin gördüğü numara, "#" işareti olmadan.
/// Phone: teslimat telefonu, yoksa siparişin telefonu. Source: siparişin geldiği yer (web, pos…). Tutarlar KDV dahildir.
/// CurrencyCode: mağazanın para birimi (TRY); okunmadıysa null.
/// </summary>
public sealed record ShopifySiteOrder(
    string Id,
    string Number,
    DateTimeOffset? Date,
    DateTimeOffset? CancelledAt,
    string? FinancialStatus,
    string? FulfillmentStatus,
    string? Source,
    string? Email,
    string? Phone,
    string? Note,
    IReadOnlyList<string> PaymentNames,
    decimal Total,
    decimal TaxTotal,
    decimal ShippingTotal,
    ShopifySiteOrderAddress? Address,
    IReadOnlyList<ShopifySiteOrderLine> Lines,
    IReadOnlyList<ShopifySiteOrderPackage> Packages,
    string? CurrencyCode = null)
{
    /// <summary>Siparişin kendi sitesinden, mağazasından ya da panelinden geldiği kaynaklar; diğerleri pazaryeri ve uygulamalardır.</summary>
    private static readonly HashSet<string> OwnSources = new(StringComparer.OrdinalIgnoreCase) { "web", "pos", "shopify_draft_order", "iphone", "android" };

    public bool IsFromOwnStore => Source is not null && OwnSources.Contains(Source);

    /// <summary>Para alındı (bir kısmı da olsa). Yalnız bloke edilmiş kart tutarı (AUTHORIZED) alınmış sayılmaz.</summary>
    public bool IsPaid => FinancialStatus is "PAID" or "PARTIALLY_PAID" or "PARTIALLY_REFUNDED";

    /// <summary>Takip numarası yazılmış ilk gönderi, yoksa ilk gönderi.</summary>
    public ShopifySiteOrderPackage? MainPackage => Packages.FirstOrDefault(p => p.TrackingNumber is not null) ?? Packages.FirstOrDefault();
}

/// <summary>Teslimat adresi. Türkiye'de Shopify ili <see cref="Province"/>, ilçeyi <see cref="City"/> alanında tutar.</summary>
public sealed record ShopifySiteOrderAddress(
    string? Name, string? Phone, string? AddressLine, string? City, string? Province, string? CountryCode, string? PostalCode);

/// <summary>Sipariş satırı. Quantity: iptal / iade edilenler düşülmüş adet. VatRate yüzde (20).</summary>
public sealed record ShopifySiteOrderLine(
    string Id, string? ProductName, string? VariantName, string? Sku, int Quantity, decimal UnitPrice, decimal VatRate, string? ImageUrl);

/// <summary>Gönderi. IsDelivered: kargo teslim edildiğini bildirdi.</summary>
public sealed record ShopifySiteOrderPackage(string? TrackingCompany, string? TrackingNumber, string? TrackingUrl, bool IsDelivered);

/// <summary>Sipariş sayfası (cursor sayfalama): sonraki sayfa <see cref="EndCursor"/> ile istenir.</summary>
public sealed record ShopifySiteOrderPage(IReadOnlyList<ShopifySiteOrder> Orders, bool HasNextPage, string? EndCursor);

/// <summary>
/// Shopify siparişinin durumu tek kodda. Shopify durumu ayrı alanlarda tutar: iptal tarihi (<c>cancelledAt</c>), ödeme durumu
/// (<c>displayFinancialStatus</c>) ve gönderim durumu (<c>displayFulfillmentStatus</c>).
/// </summary>
public static class ShopifyOrderStatusKeys
{
    /// <summary>Hazırlanmadı ve parası alınmadı (havale, kapıda ödeme). Shopify'da karşılığı olan bir kod değildir.</summary>
    public const string WaitingPayment = "WAITING_PAYMENT";
    public const string Unfulfilled = "UNFULFILLED";
    public const string OnHold = "ON_HOLD";
    public const string Scheduled = "SCHEDULED";
    public const string InProgress = "IN_PROGRESS";
    public const string PartiallyFulfilled = "PARTIALLY_FULFILLED";
    public const string Fulfilled = "FULFILLED";
    /// <summary>Bütün gönderiler teslim edildi; Shopify'ın gönderim durumu teslimde değişmez.</summary>
    public const string Delivered = "DELIVERED";
    public const string Cancelled = "CANCELLED";
    public const string Refunded = "REFUNDED";

    /// <summary>Shopify'ın aynı anlama gelen gönderim durumları.</summary>
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
    {
        ["OPEN"] = Unfulfilled,
        ["PENDING_FULFILLMENT"] = InProgress,
        ["REQUEST_DECLINED"] = InProgress,
    };

    public static string Resolve(ShopifySiteOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        if (order.CancelledAt is not null)
            return Cancelled;
        if (order.FinancialStatus == "REFUNDED")
            return Refunded;

        var status = string.IsNullOrEmpty(order.FulfillmentStatus) ? Unfulfilled : order.FulfillmentStatus;
        status = Aliases.GetValueOrDefault(status, status);
        return status switch
        {
            Unfulfilled when order.FinancialStatus is "PENDING" or "EXPIRED" or "VOIDED" => WaitingPayment,
            Fulfilled when order.Packages.Count > 0 && order.Packages.All(p => p.IsDelivered) => Delivered,
            _ => status,
        };
    }
}

/// <summary>Shopify işlemi kabul etmedi (siparişin durumu uygun değil, izin yok); hiçbir şey değişmemiştir.</summary>
public sealed class ShopifyRequestRejectedException(string message) : InvalidOperationException(message);
