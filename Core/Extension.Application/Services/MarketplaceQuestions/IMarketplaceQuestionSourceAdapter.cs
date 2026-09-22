using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Bir pazaryerinin müşteri sorularını ortak modele çeviren adaptör. Sayfalar 1 tabanlıdır ve sorular
/// eskiden yeniye sıralı gelir; böylece tarama yarıda kesilirse kaldığı yer son işlenen sorudur.
/// </summary>
public interface IMarketplaceQuestionSourceAdapter
{
    /// <summary>ExtensionDefinitions.Code ile aynı (küçük harf).</summary>
    string ProviderCode { get; }

    /// <summary>Sağlayıcının tek sorguda kabul ettiği en geniş tarih aralığı; null = sınır yok.</summary>
    TimeSpan? MaxWindow { get; }

    /// <summary>
    /// Pencere değişiklik tarihine mi uygulanıyor. false ise (Trendyol: oluşturulma tarihi) sonradan cevaplanan
    /// eski soruların yakalanması için pencere, açık kalan en eski sorunun tarihine kadar genişletilir.
    /// </summary>
    bool IsModifiedDateWindow { get; }

    Task<MarketplaceQuestionSourcePage> FetchAsync(Guid companyId, DateTime windowStart, DateTime windowEnd, int page, CancellationToken cancellationToken = default);
}
