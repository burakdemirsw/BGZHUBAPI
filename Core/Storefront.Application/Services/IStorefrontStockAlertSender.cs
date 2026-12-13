using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Application.Services;

/// <summary>Yeniden stoka giren ürünü bekleyen ziyaretçilere SMS gönderir.</summary>
public interface IStorefrontStockAlertSender
{
    /// <summary>
    /// Ürün dizininde stoka girmiş görünen ürünleri siteden canlı okur, beklenen varyant satılabiliyorsa SMS gönderir.
    /// Gönderilen SMS sayısını döner.
    /// </summary>
    Task<int> SendDueAsync(CancellationToken cancellationToken = default);
}
