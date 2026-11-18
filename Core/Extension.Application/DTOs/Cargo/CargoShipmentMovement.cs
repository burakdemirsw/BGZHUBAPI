using System;

namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Kargo gönderisinin tek bir hareketi (şube, statü, teslim bilgisi); firmadan bağımsız biçim.
/// Liste firmanın hareket sırasına (<paramref name="Sequence"/>) göre eskiden yeniye dizilir.
/// Firma tarihleri metin döndürdüğü için okunamayan tarih null kalır.
/// </summary>
/// <param name="Sequence">Firmanın hareket sıra numarası.</param>
/// <param name="Status">Hareketin statüsü ("KARGO KABUL", "TESLİM EDİLDİ" ...).</param>
/// <param name="EventDate">Hareketin tarihi.</param>
/// <param name="Location">Hareketin olduğu şube / aktarma merkezi.</param>
/// <param name="Description">Firmanın harekete eklediği açıklama.</param>
/// <param name="DeliveryDate">Teslim tarihi; yalnızca teslim hareketinde dolu.</param>
/// <param name="DeliveredTo">Teslim alan kişi; yalnızca teslim hareketinde dolu.</param>
public sealed record CargoShipmentMovement(
    int? Sequence,
    string? Status,
    DateTime? EventDate,
    string? Location,
    string? Description,
    DateTime? DeliveryDate,
    string? DeliveredTo);
