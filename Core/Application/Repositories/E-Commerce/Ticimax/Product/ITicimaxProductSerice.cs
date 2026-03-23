using System;
using System.Threading.Tasks;

namespace ExternalServices.Ticimax.Product;

/// <summary>
/// Ticimax ürün işlemleri için servis arayüzü.
/// </summary>
public interface ITicimaxProductService
{
    /// <summary>
    /// Barkod ile Ticimax'tan ürün (varyasyon) detayını getirir.
    /// </summary>
    /// <param name="integrationUserId">Entegrasyon kullanıcı ID'si.</param>
    /// <param name="companyId">Şirket ID'si.</param>
    /// <param name="barcode">Aranacak barkod değeri.</param>
    /// <returns>Ürün detay sonucu.</returns>
    Task<TicimaxGetProductResult> GetProductByBarcodeAsync(
        Guid integrationUserId,
        Guid companyId,
        string barcode);
}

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
