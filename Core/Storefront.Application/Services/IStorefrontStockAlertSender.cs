using System;
using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Application.Services;

/// <summary>
/// Yeniden stoka giren ürünü bekleyen ziyaretçilere SMS gönderir; gün ve saat sınırı yoktur. İki yöntem de ürünü siteden
/// canlı okur; aynı anda çalışırlarsa SMS yine bir kez gider.
/// </summary>
public interface IStorefrontStockAlertSender
{
    /// <summary>Sitenin bildirdiği (webhook) ürünün haberini hemen gönderir. Gönderilen SMS sayısını döner.</summary>
    Task<int> SendForProductAsync(Guid companyExtensionId, string externalProductId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bildirimle gönderilemeyen haberleri tamamlar: bildirim göndermeyen siteler ve hata alan SMS'ler.
    /// Gönderilen SMS sayısını döner.
    /// </summary>
    Task<int> SendDueAsync(CancellationToken cancellationToken = default);
}
