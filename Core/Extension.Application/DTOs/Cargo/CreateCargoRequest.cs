using System.Collections.Generic;

namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Tüm kargo firmaları (MNG, Aras, Yurtiçi, Sürat, Hepsijet) için ortak kargo oluşturma isteği.
/// Her servis bu modeli kendi firmasının sözleşmesine çevirir.
/// </summary>
public sealed record CreateCargoRequest
{
    public CargoOrderInfo Order { get; init; } = new();
    public CargoRecipientInfo Recipient { get; init; } = new();

    /// <summary>Gönderi parçaları (koli); en az bir parça zorunludur.</summary>
    public List<CargoPieceInfo> Pieces { get; init; } = [];
}
