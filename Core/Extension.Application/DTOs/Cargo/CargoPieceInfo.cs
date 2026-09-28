namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Gönderinin tek bir parçası (koli).
/// </summary>
public sealed record CargoPieceInfo
{
    /// <summary>Parça barkodu; boşsa firmanın ürettiği/ReferenceId tabanlı barkod kullanılır.</summary>
    public string? Barcode { get; init; }

    public int Desi { get; init; }
    public int Kg { get; init; }
    public string? Content { get; init; }
}
