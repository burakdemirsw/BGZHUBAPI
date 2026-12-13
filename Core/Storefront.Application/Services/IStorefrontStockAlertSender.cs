using System;
using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Application.Services;

/// <summary>
/// Yeniden stoka giren ürünü bekleyen ziyaretçilere SMS gönderir. İki yöntem de ürünü siteden canlı okur ve yalnız işin
/// ayarındaki saatlerde gönderir; aynı anda çalışırlarsa SMS yine bir kez gider.
/// </summary>
public interface IStorefrontStockAlertSender
{
    /// <summary>Sitenin bildirdiği (webhook) ürünün haberini hemen gönderir. Gönderilen SMS sayısını döner.</summary>
    Task<int> SendForProductAsync(Guid companyExtensionId, string externalProductId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bildirimle gönderilemeyen haberleri tamamlar: bildirim göndermeyen siteler, gece bekletilenler ve hata alanlar.
    /// Gönderilen SMS sayısını döner.
    /// </summary>
    Task<int> SendDueAsync(CancellationToken cancellationToken = default);
}
