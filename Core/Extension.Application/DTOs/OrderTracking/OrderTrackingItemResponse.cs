using System.Collections.Generic;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Siparişin bir ürün satırı. İade talebi ekranı iade edilecek ürünleri bu listeden seçtirir.
///
/// Tutarlar müşteriye gösterildiği için <paramref name="UnitPrice"/> ve <paramref name="TotalAmount"/>
/// <b>KDV dahildir</b>; sağlayıcıdan gelen KDV hariç değerler karşılaştırma için
/// <paramref name="UnitPriceExcludingVat"/> / <paramref name="TotalAmountExcludingVat"/> alanlarındadır.
/// </summary>
public sealed record OrderTrackingItemResponse(
    int LineId,
    string? ProductName,
    string? StockCode,
    string? Barcode,
    double Quantity,
    double UnitPrice,
    double TotalAmount,
    double VatRate,
    double VatAmount,
    double UnitPriceExcludingVat,
    double TotalAmountExcludingVat,
    string? ImageUrl,
    int StatusCode,
    string? StatusName,
    List<string> Options);
