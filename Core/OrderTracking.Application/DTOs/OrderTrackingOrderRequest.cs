using System;

namespace OrderTracking.Application.DTOs;

/// <summary>
/// Sipariş takip ekranının sipariş bazlı istekleri (sorgulama, detay, doğrulama kodu, talep listeleri).
/// Şirket, siparişin okunacağı sağlayıcı ve sipariş numarası tek modelde taşınır.
/// </summary>
public sealed record OrderTrackingOrderRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string OrderNo);
