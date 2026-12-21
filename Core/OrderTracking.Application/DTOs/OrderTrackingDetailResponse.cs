using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs;

/// <summary>
/// Siparişin tüm bilgileri: sorgulama özetine ek olarak durum kodu, kargo takip bağlantısı,
/// tutarlar, ödeme tipi, teslimat adresi ve ürün satırları.
///
/// Fatura bilgisi sağlayıcı faturayı kesince dolar:
/// <paramref name="InvoiceUrl"/> sitenin e-arşiv/e-fatura görüntüleme adresidir, kesilmemiş faturada boştur.
///
/// <paramref name="PaymentTypeCode"/> iade yönteminin sınıfıdır (<see cref="OrderTrackingPaymentTypeCodes"/>:
/// CCPayment / BankPayment / GiftCodePayment); sağlayıcının kendi kodu
/// <paramref name="ProviderPaymentTypeCode"/>'dadır.
///
/// <paramref name="ReturnBlockReasons"/> iade talebinin neden açılamadığını müşteriye gösterilecek
/// metinlerle açıklar; <paramref name="CanRequestReturn"/> true ise boş listedir.
///
/// <paramref name="TotalAmount"/> siparişin ödenecek genel toplamıdır: KDV, kargo ücreti, indirim ve
/// kapıda ödeme gibi tüm ek kalemler dahildir (sağlayıcının kendi genel toplamı okunur). Bu yüzden
/// ekranda <paramref name="CargoAmount"/> ile toplanmaz — kargo ücreti yalnızca bilgi amaçlı döner.
/// KDV hariç ürün toplamı <paramref name="TotalAmountExcludingVat"/>'tadır.
///
/// <paramref name="Progress"/> siparişin aşamasıdır (<see cref="OrderTrackingProgress"/>: received / preparing / shipped /
/// delivered); iptal ya da iade edilen siparişte null. Müşteri sayfasının Rota tasarımı aşama çizgisini bununla çizer.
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
    string? InvoiceNumber,
    DateTime? InvoiceDate,
    string? InvoiceUrl,
    bool CanRequestReturn,
    List<string> ReturnBlockReasons,
    double TotalAmount,
    double TotalAmountExcludingVat,
    double TotalVat,
    double CargoAmount,
    string? PaymentTypeCode,
    int? ProviderPaymentTypeCode,
    string? PaymentTypeName,
    string? OrderNote,
    OrderTrackingAddressResponse? DeliveryAddress,
    List<OrderTrackingItemResponse> Items,
    string? Progress = null);
