using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services;

/// <summary>
/// Sipariş Takip &amp; İade'nin telefon bildirimleri. Hata dışarı taşınmaz (yalnız loglanır); iade akışını kesmez.
/// </summary>
public interface IWmsReturnClaimPushNotifier
{
    /// <summary>Müşteri iade talebi açtı: talep no, sipariş no ve iade nedeni; kargo / SMS sorunu varsa uyarı satırı.</summary>
    Task NotifyCreatedAsync(WmsReturnClaimCreatedPush claim, CancellationToken cancellationToken = default);
}
