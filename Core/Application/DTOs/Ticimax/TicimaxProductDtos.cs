namespace Application.DTOs.Ticimax;

// ══════════════════════════════════════
//  TICIMAX PRODUCT DTOs
// ══════════════════════════════════════

/// <summary>
/// Ticimax barkod ile ürün sorgulama sonucu.
/// </summary>
public record TicimaxGetProductResult(
    bool Success,
    string Message,
    TicimaxProductDetail? Product);

/// <summary>
/// Ticimax'ten dönen ürün (varyasyon) detayı.
/// </summary>
public record TicimaxProductDetail(
    string? Barkod,
    string? StokKodu,
    double SatisFiyati,
    double IndirimliFiyati,
    double StokAdedi);
