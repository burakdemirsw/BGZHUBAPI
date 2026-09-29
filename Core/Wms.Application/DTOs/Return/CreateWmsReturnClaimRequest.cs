using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Return;

/// <summary>
/// Müşterinin iade talebi. Sipariş ve şirket rotadan gelir; belge numarası servis tarafından üretilir.
/// Talep açıldıktan sonra paket kargo firmasına da bildirilir: <paramref name="CargoExtensionId"/>
/// gönderinin açılacağı firmayı, <paramref name="PieceCount"/> / <paramref name="Desi"/> /
/// <paramref name="Kg"/> paket ölçülerini verir (boşsa tek koli / 1 desi / 1 kg). Gönderi açılamazsa
/// talep yine oluşur; sonuçta durumu bildirilir.
/// </summary>
public sealed record CreateWmsReturnClaimRequest(
    List<CreateWmsReturnClaimLineRequest> Items,
    string? ReturnReasonCode = null,
    string? AfterReturnActionCode = null,
    Guid? CargoExtensionId = null,
    string? CustomerNote = null,
    int? PieceCount = null,
    int? Desi = null,
    int? Kg = null);
