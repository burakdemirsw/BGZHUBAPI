using System.Collections.Generic;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Kargo gönderisi açıldığında dönen sonuç: kaydedilen gönderi ve firmanın ürettiği etiketler.
/// Etiketler (ZPL) veritabanında saklanmaz — yalnızca bu yanıtta döner, ham cevabın tamamı
/// dbo.CargoShipments'tadır; etiket üretmeyen firmalarda liste boştur.
/// </summary>
public sealed record WmsReturnClaimCargoResultResponse(
    WmsReturnClaimCargoResponse Cargo,
    IReadOnlyList<string> ZplLabels);
