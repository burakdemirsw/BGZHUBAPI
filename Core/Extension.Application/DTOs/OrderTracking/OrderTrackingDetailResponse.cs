using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.OrderTracking;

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
    double TotalVat,
    double CargoAmount,
    string? PaymentTypeCode,
    int? ProviderPaymentTypeCode,
    string? PaymentTypeName,
    string? OrderNote,
    OrderTrackingAddressResponse? DeliveryAddress,
    List<OrderTrackingItemResponse> Items);
