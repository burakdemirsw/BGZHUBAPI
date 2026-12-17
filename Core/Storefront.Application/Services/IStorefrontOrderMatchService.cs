using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Storefront.Application.Services;

/// <summary>
/// Sitedeki siparişi sohbete bağlar (dbo.StorefrontOrderChecks → dbo.StorefrontAttributedOrders): sipariş siteden okunur, telefonu
/// ya da üyesi son 30 günün sohbetleriyle karşılaştırılır. Sohbette konuşulan ürün alındıysa kesin, alınmadıysa olası satıştır.
/// </summary>
public interface IStorefrontOrderMatchService
{
    /// <summary>Bakma saati gelen siparişler, en eski önce; lisansı durmuş şirketlerinki dönmez.</summary>
    Task<IReadOnlyList<Guid>> GetDueAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Siparişe bakar: bağlarsa true. Okunamayan ya da ödemesi tamamlanmamış sipariş seyrekleşen aralıklarla yeniden denenir,
    /// denemeler bitince sıradan çıkar.
    /// </summary>
    Task<bool> CheckAsync(Guid checkId, CancellationToken cancellationToken = default);
}
