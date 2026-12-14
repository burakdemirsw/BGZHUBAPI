using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.SiteKnowledge;

namespace Storefront.Application.Services;

/// <summary>Mağazanın sitesindeki bilgi sayfalarını (iade, kargo, iletişim, sık sorulan sorular…) bulup okur.</summary>
public interface IStorefrontSiteReader
{
    /// <summary>
    /// Verilen sayfa, sitenin bilgi sayfaları ve ana sayfa; ürün, kategori ve üyelik sayfaları okunmaz. Adres açılamazsa hata
    /// verir, okunabilen metin yoksa liste boştur. Sunucunun iç ağındaki adreslere istek gitmez.
    /// </summary>
    Task<IReadOnlyList<StorefrontSitePage>> ReadAsync(Uri address, CancellationToken cancellationToken = default);
}
