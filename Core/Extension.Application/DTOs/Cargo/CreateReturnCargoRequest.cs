using System.Collections.Generic;

namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// İade gönderisi oluşturma isteği (DHL createReturnOrder). Yön normal gönderinin tersidir:
/// paketi <see cref="Shipper"/> olarak verilen müşteri (siparişin sahibi) verir, gönderi şirketin
/// kargo hesabına açılır ve firma müşteriye gösterilecek iade etiketi adresini döner.
/// Gönderici ad/adres/il/ilçe + bir telefon ile verilir; müşteri numarası taşımaz.
/// </summary>
public sealed record CreateReturnCargoRequest
{
    public CargoOrderInfo Order { get; init; } = new();

    /// <summary>Paketi verecek taraf: siparişin müşterisi (sağlayıcıdaki teslimat adresiyle).</summary>
    public CargoPartyInfo Shipper { get; init; } = new();

    /// <summary>
    /// Paketi teslim alacak taraf (şirketin kargo hesabı). Yalnızca ayrı iade ucu olmayan
    /// firmalarda kullanılır: gönderi normal uçtan açılır ve bu taraf alıcı yazılır.
    /// DHL createReturnOrder'da hesap sahibi zaten şirket olduğundan gönderilmez.
    /// </summary>
    public CargoPartyInfo? Receiver { get; init; }

    /// <summary>Gönderi parçaları (koli); en az bir parça zorunludur.</summary>
    public List<CargoPieceInfo> Pieces { get; init; } = [];
}
