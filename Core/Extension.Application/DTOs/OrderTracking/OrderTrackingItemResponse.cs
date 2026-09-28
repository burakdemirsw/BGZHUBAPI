using System.Collections.Generic;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Siparişin bir ürün satırı. İade talebi ekranı iade edilecek ürünleri bu listeden seçtirir.
/// </summary>
public sealed record OrderTrackingItemResponse(
    int LineId,
    string? ProductName,
    string? StockCode,
    string? Barcode,
    double Quantity,
    double UnitPrice,
    double TotalAmount,
    string? ImageUrl,
    int StatusCode,
    string? StatusName,
    List<string> Options);
