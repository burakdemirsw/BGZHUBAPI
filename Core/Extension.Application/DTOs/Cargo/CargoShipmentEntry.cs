using System;

namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Firmada açılmış bir gönderinin kaydedilecek bilgileri (dbo.CargoShipments).
/// </summary>
public sealed record CargoShipmentEntry(
    Guid CompanyId,
    string ProviderCode,
    string? OrderNumber,
    string ReferenceId,
    bool IsReturn,
    string? TrackingNumber,
    string? TrackingUrl,
    string? BarcodeZplCode,
    int PackagingType,
    int PaymentType,
    bool IsCashOnDelivery,
    decimal CodAmount,
    int PieceCount,
    int Desi,
    int Kg);
