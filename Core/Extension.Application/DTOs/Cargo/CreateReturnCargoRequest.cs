using System.Collections.Generic;

namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// İade gönderisi oluşturma isteği (DHL createReturnOrder). Yön normal gönderinin tersidir:
/// paketi müşteri verir, gönderi <see cref="Shipper"/> olarak tanımlanan tarafın (şirketin)
/// hesabına açılır ve firma müşteriye gösterilecek iade etiketi adresini döner.
/// Gönderici ya müşteri numarasıyla (<c>CustomerId</c>) ya da ad/adres/il/ilçe + bir telefon ile verilir.
/// </summary>
public sealed record CreateReturnCargoRequest
{
    public CargoOrderInfo Order { get; init; } = new();

    /// <summary>İadeyi teslim alacak taraf (şirketin kargo hesabı / deposu).</summary>
    public CargoPartyInfo Shipper { get; init; } = new();

    /// <summary>Gönderi parçaları (koli); en az bir parça zorunludur.</summary>
    public List<CargoPieceInfo> Pieces { get; init; } = [];
}
