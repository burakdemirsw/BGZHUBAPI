using System;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Sipariş sorgulama ekranının tek satırı: sipariş, durum, kargo firması ve takip numarası.
/// Müşteriye açık olduğu için ad soyad maskelenmiş döner; ürünler ve tutarlar detay ucundadır.
/// </summary>
public sealed record OrderTrackingSummaryResponse(
    string OrderNumber,
    string? CustomerName,
    DateTime? OrderDate,
    string? StatusName,
    string? CargoCompanyName,
    string? CargoTrackingNumber,
    bool CanRequestReturn);
