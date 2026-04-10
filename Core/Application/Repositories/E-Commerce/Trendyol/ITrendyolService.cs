using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Application.DTOs.Trendyol;

namespace Application.Services;

/// <summary>
/// Trendyol marketplace entegrasyon servisi.
/// </summary>
public interface ITrendyolService
{
    /// <summary>
    /// Trendyol API için Basic Auth ve User-Agent header'ları ayarlanmış HttpClient döndürür.
    /// </summary>
    Task<HttpClient> GetTrendyolClientAsync(Guid integrationUserId, Guid companyId);

    /// <summary>
    /// Trendyol bağlantısını test eder.
    /// </summary>
    Task<bool> TestTrendyolAsync(Guid integrationUserId, Guid companyId);
    Task<List<TrendyolBrand>> GetBrandsAsync(TrendyolGetBrandsRequest request);
    /// <summary>
    /// Trendyol müşteri sorularını filtreli olarak çeker.
    /// GET /integration/qna/sellers/{sellerId}/questions/filter
    /// </summary>
    Task<TrendyolQuestionsPagedResponse> GetQuestionsAsync(TrendyolQuestionsFilterRequest request);

    /// <summary>
    /// Trendyol müşteri sorusunu ID ile çeker.
    /// GET /integration/qna/sellers/{sellerId}/questions/{id}
    /// </summary>
    Task<TrendyolQuestionDto> GetQuestionByIdAsync(TrendyolGetQuestionByIdRequest request);

    /// <summary>
    /// Trendyol müşteri sorusunu cevaplar.
    /// POST /integration/qna/sellers/{sellerId}/questions/{questionId}/answers
    /// Cevap metni 10-2000 karakter arasında olmalıdır.
    /// </summary>
    Task<TrendyolAnswerQuestionResponse> AnswerQuestionAsync(TrendyolAnswerQuestionRequest request);

    /// <summary>
    /// Trendyol sorularını çeker, her soru için müşteri kaydı açar,
    /// Conversation oluşturur ve soru metnini mesaj olarak kaydeder.
    /// CompanyId bazında çalışır.
    /// </summary>
    Task<TrendyolSyncQuestionsResponse> SyncQuestionsAsync(TrendyolSyncQuestionsRequest request);

    /// <summary>
    /// Trendyol marka listesini sayfalı olarak çeker.
    /// GET /sapigw/brands?page={page}&amp;size={size}
    /// </summary>

    /// <summary>
    /// Trendyol mağaza ürünlerini filtreli olarak çeker.
    /// GET /integration/product/sellers/{sellerId}/products
    /// </summary>
    Task<TrendyolProductsPagedResponse> FilterProductsAsync(TrendyolFilterProductsRequest request);

    /// <summary>
    /// Trendyol sipariş paketlerini filtreli olarak çeker.
    /// GET /integration/order/sellers/{sellerId}/orders
    /// </summary>
    Task<TrendyolShipmentPackagesPagedResponse> GetShipmentPackagesAsync(TrendyolShipmentPackagesFilterRequest request);

    /// <summary>
    /// Trendyol ürünlerini DB'deki Product tablosuna senkronize eder.
    /// Tüm sayfaları otomatik çeker, Barcode bazlı eşleşme yapar.
    /// Yeni ürün ekler, mevcut olanları günceller.
    /// </summary>
    Task<TrendyolSyncProductsResponse> SyncProductsAsync(TrendyolSyncProductsRequest request);

    /// <summary>
    /// Trendyol ürünleri ile DB'deki ürünleri karşılaştırarak senkronizasyon sağlık durumunu döner.
    /// Trendyol API'deki toplam ürün sayısı, DB'deki ürün sayısı, eksik ürün ve embedding durumu bilgisi verir.
    /// </summary>
    Task<TrendyolProductSyncHealthResponse> GetProductSyncHealthAsync(TrendyolProductSyncHealthRequest request);

    /// <summary>
    /// Trendyol ürünlerini DB'ye senkronize eder ve ardından embedding eksik ürünleri indexler.
    /// Tam pipeline: Sync + Index.
    /// </summary>
    Task<TrendyolSyncProductsResponse> SyncAndReportProductsAsync(TrendyolSyncProductsRequest request);
}
