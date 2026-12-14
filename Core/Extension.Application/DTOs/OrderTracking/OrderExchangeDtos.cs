using System.Collections.Generic;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>Sipariş satırının yerine gönderilebilecek seçenek: aynı ürünün sitede satışta ve stokta olan bedeni / rengi.</summary>
/// <param name="VariantId">Sitedeki seçenek kimliği.</param>
/// <param name="Description">Müşteriye gösterilen ad ("Siyah / M"); seçenek adı yoksa ürün adı.</param>
/// <param name="Stock">Satılabilir adet. Stoksuz satılan üründe sipariş adedini karşılayacak kadar büyük bir sayıdır.</param>
/// <param name="IsSameVariant">Siparişteki seçeneğin kendisi (kusurlu ürünün yenisi için).</param>
public sealed record OrderExchangeVariant(
    string VariantId,
    string Description,
    int Stock,
    bool IsSameVariant,
    string? ImageUrl);

/// <summary>Bir sipariş satırının değişim seçenekleri; uygun seçenek kalmadıysa liste boştur.</summary>
public sealed record OrderExchangeLineOptions(string LineId, IReadOnlyList<OrderExchangeVariant> Variants);

/// <summary>Değişim siparişinin satırı: iade edilen sipariş satırı ve yerine gönderilecek seçenek.</summary>
public sealed record OrderExchangeOrderLine(string LineId, string VariantId, int Quantity);

/// <summary>Sitede açılacak değişim siparişi.</summary>
/// <param name="OrderNumber">İade edilen sipariş; müşteri, adres ve fiyat buradan alınır.</param>
/// <param name="Reference">İade talebi numarası. Sipariş notuna yazılır; aynı talebe ikinci sipariş açılmaması bununla denetlenir.</param>
public sealed record OrderExchangeOrderRequest(
    string OrderNumber,
    string Reference,
    IReadOnlyList<OrderExchangeOrderLine> Lines);

/// <summary>Açılan değişim siparişi.</summary>
/// <param name="IsExisting">Bu talebin siparişi sitede zaten vardı; yenisi açılmadı.</param>
public sealed record OrderExchangeOrderResult(string OrderNumber, bool IsExisting);
