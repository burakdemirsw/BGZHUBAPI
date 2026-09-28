using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Siparişin tüm bilgileri: sorgulama özetine ek olarak durum kodu, kargo takip bağlantısı,
/// tutarlar, teslimat adresi ve ürün satırları.
/// </summary>
public sealed record OrderTrackingDetailResponse(
    string OrderNumber,
    string? CustomerName,
    DateTime? OrderDate,
    int StatusCode,
    string? StatusName,
    string? CargoCompanyName,
    string? CargoTrackingNumber,
    string? CargoTrackingLink,
    bool CanRequestReturn,
    double TotalAmount,
    double TotalVat,
    double CargoAmount,
    string? OrderNote,
    OrderTrackingAddressResponse? DeliveryAddress,
    List<OrderTrackingItemResponse> Items);
