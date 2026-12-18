using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Sorunun ürününü şirketin e-ticaret sitesinden okur (Soru &amp; Cevap Ayarları → Ürün Bilgisi). Site ürünlerini Web Sitesi AI
/// Asistanı'nın ürün okuyucuları okur; uygulaması bu yüzden Storefront katmanındadır. Okuyucusu olmayan site listede çıkmaz.
/// </summary>
public interface IMarketplaceQuestionSiteProductReader
{
    /// <summary>Şirketin ürünü okunabilen siteleri (Eklentiler'de bağlı olanlar; kapalı eklenti de listelenir).</summary>
    Task<IReadOnlyList<MarketplaceQuestionSiteOption>> GetSitesAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürünü seçili sitede arar: önce barkodlar, sonra ürün kodu. Site şirketin değilse, kapalıysa ya da ürün bulunamazsa null;
    /// site okunamazsa istisna fırlatır (çağıran site bilgisi olmadan devam eder).
    /// </summary>
    Task<MarketplaceQuestionSiteProduct?> FindProductAsync(
        Guid companyId, Guid companyExtensionId, MarketplaceQuestionSiteProductQuery query, CancellationToken cancellationToken = default);
}
