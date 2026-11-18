using System.Collections.Generic;
using Extension.Application.DTOs.Cargo;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// İade talebine açılmış kargo gönderisinin hareketleri (sipariş takip ekranı ve personel talep detayı).
///
/// Hareket sorgusu yalnızca DHL (MNG) için vardır: başka firmada <paramref name="IsTrackingSupported"/>
/// false ve hareket listesi boştur. Firma sorgusu hata verirse ekran bozulmasın diye istek başarılı
/// döner; <paramref name="IsQueryFailed"/> true olur ve hareket listesi boştur. Sorgu başarılı ama
/// liste boşsa gönderi firmada henüz hareket görmemiştir.
/// </summary>
/// <param name="ClaimNumber">İade talebinin numarası.</param>
/// <param name="CargoCompanyName">Kargo firmasının adı.</param>
/// <param name="TrackingNumber">Paketi şubeye teslim ederken kullanılan referans numarası.</param>
/// <param name="IsTrackingSupported">Firmanın hareket sorgusu var mı.</param>
/// <param name="IsQueryFailed">Firma sorgusu hata verdi; hareketler alınamadı.</param>
/// <param name="Movements">Hareketler, eskiden yeniye.</param>
public sealed record OrderTrackingCargoTrackResponse(
    string? ClaimNumber,
    string? CargoCompanyName,
    string? TrackingNumber,
    bool IsTrackingSupported,
    bool IsQueryFailed,
    List<CargoShipmentMovement> Movements);
