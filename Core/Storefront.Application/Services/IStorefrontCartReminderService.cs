using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Application.Services;

/// <summary>
/// Yarım kalan sepetin hatırlatma SMS'i (dbo.StorefrontCartReminders). Yalnız kampanya SMS'ine izin veren ziyaretçiye, sepet
/// başına bir kez gider. Bağlantıyla dönüş: <see cref="IStorefrontCartResumeService"/>.
/// </summary>
public interface IStorefrontCartReminderService
{
    /// <summary>Hatırlatma zamanı gelen sepetler, en yeni önce.</summary>
    Task<IReadOnlyList<Guid>> GetDueAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Sepetin hâlâ beklediğini ve ürünlerinin satışta olduğunu doğrulayıp SMS'i gönderir. Ürünler tükendiyse ya da müşteri
    /// sitede sipariş verdiyse gönderilmedi olarak kaydeder. SMS gittiyse true.
    /// </summary>
    Task<bool> SendAsync(Guid cartId, CancellationToken cancellationToken = default);
}
