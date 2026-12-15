using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebine açılan kargo gönderisi (dbo.WmsReturnClaimCargos): talebin kimliği, paketin
/// verileceği firma (adı extension tanımından, anlaşmalı gönderi numarası şirketin iade kargo
/// tanımından okunur), gönderinin açılma tarihi ve gönderiye dair iki bilgi — gönderi geçerli mi
/// (<paramref name="IsCargoCreated"/>, iptal edilende false) ve firmaya giden referans numarası.
///
/// İade gönderisinde firmalar takip numarası üretmediği için müşteriye gösterilen ve paketi şubeye
/// teslim ederken kullanılan numara bu referanstır; gönderinin kalan alanları (paket ölçüsü,
/// etiket, ham cevap) belgede ve dbo.CargoShipments'tadır.
/// </summary>
public sealed record WmsReturnClaimCargoResponse(
    Guid Id,
    string ClaimNumber,
    string OrderNumber,
    string CargoCompanyName,
    string? CargoCustomerNo,
    bool IsCargoCreated,
    string? CargoReferenceId,
    DateTime CreatedDate);
