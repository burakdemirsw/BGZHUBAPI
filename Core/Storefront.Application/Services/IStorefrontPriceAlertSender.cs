using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Application.Services;

/// <summary>Fiyatı düşen ürünü bekleyen ziyaretçilere SMS gönderir.</summary>
public interface IStorefrontPriceAlertSender
{
    /// <summary>
    /// Ürün dizininde ucuzlamış görünen ürünleri siteden canlı okur; fiyat en az <paramref name="minDropPercent"/> düştüyse ve
    /// ürün stoktaysa SMS gönderir. Gönderilen SMS sayısını döner.
    /// </summary>
    Task<int> SendDueAsync(int minDropPercent, CancellationToken cancellationToken = default);
}
