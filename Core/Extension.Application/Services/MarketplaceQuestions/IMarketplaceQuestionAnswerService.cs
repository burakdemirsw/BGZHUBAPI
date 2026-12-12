using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap Merkezi'nden soru cevaplama: AI ile taslak üretir, onaylanan cevabı sorunun pazaryerine gönderir,
/// otomatik cevaplama açık şirketlerde uygun soruları kendiliğinden cevaplar. Ekrandan yapılan işlemler yalnızca
/// kullanıcının kendi şirketine ait sorularda yapılır.
/// </summary>
public interface IMarketplaceQuestionAnswerService
{
    /// <summary>
    /// Soru, pazaryerindeki ürün bilgisi (açıklama, özellik, beden / renk stoğu), şirketin mağaza bilgileri ve aynı ürüne
    /// panelden verilmiş önceki cevaplarla AI cevap taslağı üretir. Taslak gönderilmez; sorunun son taslağı olarak
    /// kaydedilir (otomatik iş taslağı olan soruyu yeniden işlemez).
    /// </summary>
    Task<MarketplaceQuestionAiDraftResponse> CreateAiDraftAsync(MarketplaceQuestionAiDraftRequest request, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cevabı sorunun pazaryerine gönderir, cevaplayan kullanıcıyla kaydeder ve güncel soru detayını döner.
    /// Açık olmayan ya da cevap süresi dolmuş soru cevaplanmaz.
    /// </summary>
    Task<MarketplaceQuestionDetailResponse> SendAnswerAsync(SendMarketplaceQuestionAnswerRequest request, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Şirketin otomatik cevaplaması açık pazaryerlerindeki taslağı olmayan açık sorularına (cevap süresi en yakın olanlar
    /// önce, en fazla <paramref name="maxQuestions"/>) pazaryerinin modeliyle AI taslağı üretir. Kontrol istemeyen ve
    /// konusu o pazaryerinin otomatik konularında olan taslak gönderilir; diğerleri ekranda kontrol için bekletilir.
    /// </summary>
    Task<MarketplaceQuestionAutoAnswerResult> AutoAnswerCompanyAsync(Guid companyId, int maxQuestions, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bir pazaryerinde test modunda hazırlanıp bekleyen AI cevaplarını, kullanıcının onayıyla pazaryerine gönderir (test
    /// modu kapatılırken). Yalnız açık ve son tarihi geçmemiş sorular; son tarihi en yakın önce, bir çağrıda en fazla 20.
    /// Cevap "AI otomatik" kaynağıyla, onaylayan kullanıcı adına kaydedilir; gönderilemeyen taslak hata olarak işaretlenir
    /// ve bir daha denenmez. Pazaryeri kullanıcının şirketine ait değilse 403.
    /// </summary>
    Task<MarketplaceQuestionTestDraftSendResult> SendTestDraftsAsync(SendMarketplaceQuestionTestDraftsRequest request, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Test Alanı: müşteri gibi sorulan soruyu gerçek cevaplamayla aynı akıştan (ürün bilgisi, bilgi kaynakları, mağaza
    /// bilgileri, pazaryerinin modeli) geçirir. Hiçbir şey kaydedilmez ve gönderilmez. AI'a giden metin ve ham cevap
    /// (<see cref="MarketplaceQuestionTestAnswerResponse.Log"/>) yalnız Sistem Yöneticisi'ne döner.
    /// </summary>
    Task<MarketplaceQuestionTestAnswerResponse> TestAnswerAsync(TestMarketplaceQuestionAnswerRequest request, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Test Alanı'nda seçilecek ürünler: kullanıcının şirketinin sorularında geçen ürünler (en yeni önce).</summary>
    Task<List<MarketplaceQuestionTestProductResponse>> GetTestProductsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sorunun AI Geçmişi: her denemede AI'ın gördükleri (ürün bilgisi, bilgi kaynağı / geçmiş sayıları), cevabı, gerekçesi
    /// ve verilen karar. AI'a giden tam metin ve ham cevap yalnız Sistem Yöneticisi'ne döner. Soru kullanıcının
    /// şirketine ait değilse 403.
    /// </summary>
    Task<MarketplaceQuestionAiHistoryResponse> GetAiHistoryAsync(Guid questionId, Guid userId, CancellationToken cancellationToken = default);
}
