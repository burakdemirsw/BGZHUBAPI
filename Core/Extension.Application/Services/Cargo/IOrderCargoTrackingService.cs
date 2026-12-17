using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;

namespace Extension.Application.Services.Cargo;

/// <summary>
/// Siteden okunan siparişin kargo hareketleri: siparişte takip numarası varsa ve sitedeki kargo firması Kargo Eşleme'de
/// hareket sorgusu olan bir kargoya (bugün yalnız DHL) eşlendiyse hareketler kargo firmasının API'sinden okunur.
/// </summary>
public interface IOrderCargoTrackingService
{
    /// <summary>
    /// Hareketler okunamıyorsa (takip numarası ya da kargo kodu yok, eşleme yok, firmanın hareket sorgusu yok) null. Firma
    /// sorgusu hata verirse istisna fırlatılmaz, <c>IsQueryFailed</c> true döner; çağıranın ekranı bozulmaz.
    /// </summary>
    /// <param name="companyId">Siparişin şirketi; kargo firmasına bu şirketin kargo hesabıyla sorulur.</param>
    /// <param name="siteCompanyExtensionId">Siparişin okunduğu e-ticaret sitesi (dbo.CompanyExtensions.Id).</param>
    /// <param name="shipment">Siteden okunan siparişin gönderisi (takip numarası ve sitedeki kargo kodu).</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<OrderCargoTracking?> GetTrackingAsync(
        Guid companyId,
        Guid siteCompanyExtensionId,
        OrderCargoShipment shipment,
        CancellationToken cancellationToken = default);
}
