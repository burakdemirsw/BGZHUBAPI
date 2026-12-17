using System.Collections.Generic;

namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Siparişin kargo hareketleri (<c>IOrderCargoTrackingService</c>). Hareketler eskiden yeniye; liste boşsa gönderi kargo
/// firmasında henüz hareket görmemiştir. Teslim alan kişinin adı maskelenmemiştir: müşteriye açık ekran göstermez.
/// </summary>
/// <param name="CargoName">Eşlenen uygulama kargosunun adı.</param>
/// <param name="IsQueryFailed">Firma sorgusu hata verdi ya da süresinde cevap gelmedi; hareketler alınamadı.</param>
/// <param name="Movements">Hareketler, eskiden yeniye.</param>
public sealed record OrderCargoTracking(
    string CargoName,
    bool IsQueryFailed,
    IReadOnlyList<CargoShipmentMovement> Movements);
