using System;

namespace OrderTracking.Application.DTOs.OrderShipment;

/// <summary>
/// Siparişin kargo gönderisi (dbo.WmsOrderShipments). Sağlayıcı ve kargo firması adları extension
/// tanımından okunur.
///
/// <paramref name="ReferenceNumber"/> kargo firmasına giden kargo numarasıdır (hesap genelinde sürekli
/// artan 10 haneli sayı); gönderi firmada bu numarayla izlenir. <paramref name="TrackingNumber"/>
/// firmanın ayrıca verdiği takip numarasıdır — DHL gönderi açılırken üretmez, Aras referansı döner.
/// </summary>
public sealed record WmsOrderShipmentResponse(
    Guid Id,
    string ExtensionCode,
    string? ExtensionName,
    string OrderNumber,
    Guid CargoExtensionId,
    string? CargoCompanyCode,
    string? CargoCompanyName,
    string ReferenceNumber,
    string? TrackingNumber,
    string? TrackingUrl,
    byte PaymentType,
    bool IsCashOnDelivery,
    decimal CodAmount,
    int PieceCount,
    int Desi,
    int Kg,
    bool IsCancelled,
    DateTime? CancelledDate,
    DateTime CreatedDate);
