using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Müşterinin iade talebi. Şirket, sağlayıcı ve sipariş numarası istekte taşınır; belge numarası
/// servis tarafından üretilir.
/// Müşterinin adı istekte taşınmaz: belgeye sağlayıcıdaki maskelenmemiş ad yazılır
/// (<c>IOrderTrackingService.GetOrderCustomerNameAsync</c>), çünkü müşteriye açık uçlar adı maskeli döner.
///
/// Talep açıldıktan sonra paket kargo firmasına da bildirilir: <paramref name="CargoExtensionId"/>
/// gönderinin açılacağı firmayı, <paramref name="PieceCount"/> / <paramref name="Desi"/> /
/// <paramref name="Kg"/> paket ölçülerini verir (boşsa tek koli / 1 desi / 1 kg). Gönderi açılamazsa
/// talep yine oluşur; sonuçta durumu bildirilir.
/// </summary>
public sealed record CreateWmsReturnClaimRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string OrderNo,
    List<CreateWmsReturnClaimLineRequest> Items,
    string? ReturnReasonCode = null,
    string? AfterReturnActionCode = null,
    Guid? CargoExtensionId = null,
    string? CustomerNote = null,
    string? Iban = null,
    string? IbanAccountDescription = null,
    int? PieceCount = null,
    int? Desi = null,
    int? Kg = null);
