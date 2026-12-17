using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.SiteKnowledge;

namespace Storefront.Application.Services;

/// <summary>
/// Firmanın sitesindeki bilgi sayfalarını bulup okur: ürün satan sitede mağaza sayfaları (iade, kargo, iletişim, sık sorulan
/// sorular…), hizmet / yazılım sitesinde firmanın işini anlatan sayfalar (hizmetler, fiyatlar, özellikler, süreç, kılavuz…).
/// </summary>
public interface IStorefrontSiteReader
{
    /// <summary>
    /// Verilen sayfa, sitenin bilgi sayfaları ve ana sayfa; ürün, kategori ve üyelik sayfaları okunmaz. assistantMode: asistanın
    /// çalışma şekli (StorefrontCodes.AssistantModes), hangi ve kaç sayfanın okunacağını belirler. Adres açılamazsa hata verir,
    /// okunabilen metin yoksa liste boştur. Sunucunun iç ağındaki adreslere istek gitmez.
    /// </summary>
    Task<IReadOnlyList<StorefrontSitePage>> ReadAsync(Uri address, string assistantMode, CancellationToken cancellationToken = default);
}
