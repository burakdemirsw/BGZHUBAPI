using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Sipariş sorgulama ekranının tek satırı: sipariş, durum, kargo firması ve takip numarası.
/// Müşteriye açık olduğu için ad soyad maskelenmiş döner; ürünler ve tutarlar detay ucundadır.
///
/// <paramref name="ReturnBlockReasons"/> iade talebinin neden açılamadığını müşteriye gösterilecek
/// metinlerle açıklar; <paramref name="CanRequestReturn"/> true ise boş listedir.
/// </summary>
public sealed record OrderTrackingSummaryResponse(
    string OrderNumber,
    string? CustomerName,
    DateTime? OrderDate,
    string? StatusName,
    string? CargoCompanyName,
    string? CargoTrackingNumber,
    bool CanRequestReturn,
    List<string> ReturnBlockReasons);
