using System;
using System.Collections.Generic;

namespace Application.DTOs.ImageSearch
{
    // ══════════════════════════════════════════════════════════════════════════════
    // GÖRSEL ARAMA DTO'LARI
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// URL ile görsel arama isteği.
    /// </summary>
    public record ImageSearchByUrlRequest(
        Guid CompanyId,
        string ImageUrl,
        int TopK = 10,
        float MinSimilarity = 0.7f);

    /// <summary>
    /// Benzer ürün sonucu.
    /// </summary>
    public record SimilarProductResponse(
        Guid ProductId,
        string ProductCode,
        string Name,
        string? ImageUrl,
        string? ProductUrl,
        string? Brand,
        decimal? Price,
        decimal? SalePrice,
        string? Currency,
        float SimilarityScore);

    /// <summary>
    /// Görsel arama sonuçları.
    /// </summary>
    public record ImageSearchResponse(
        IEnumerable<SimilarProductResponse> Results,
        int TotalFound,
        float SearchDurationMs);

    // ══════════════════════════════════════════════════════════════════════════════
    // XML FEED DTO'LARI (Google Shopping Format)
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// XML feed'den parse edilen ürün.
    /// </summary>
    public record XmlProductDto(
        string ProductCode,           // Urun kodu
        string Name,                  // Urun adi
        string? Description,          // Aciklama
        string? ImageUrl,             // Gorsel URL
        string? ProductUrl,           // Urun sayfasi URL
        string? Brand,                // Marka
        string? Category,             // Kategori
        decimal? Price,               // Fiyat
        decimal? SalePrice,           // Indirimli fiyat
        string? Currency,             // Para birimi
        string? Availability,         // Stok durumu
        string? Condition,            // Urun durumu
        string? ItemGroupId,          // Varyant grup ID
        string? Color,                // Renk
        string? Size,                 // Beden
        string? Barcode,              // Barkod
        string? ItemCode,             // Stok kodu
        int ItemIntegrationId,        // Varyasyon/Entegrasyon ID
        int Stock,                    // Stok adedi
        bool IsActive,                // Aktif durumu (Evet/Hayir)
        Guid? CompanyId,              // Sirket ID
        Guid? IntegrationId,          // Entegrasyon ID
        List<string>? AdditionalImages, // Ek gorseller
        string ContentHash);

    /// <summary>
    /// Feed sync isteği.
    /// </summary>
    public record SyncFeedRequest(
        string FeedUrl,
        Guid CompanyId,
        Guid? IntegrationId = null);

    /// <summary>
    /// Feed senkronizasyon sağlık kontrolü isteği. Xml_Url, IntegrationProperty'den çözümlenir.
    /// </summary>
    public record FeedSyncHealthRequest(
        Guid CompanyId,
        Guid IntegrationId);

    /// <summary>
    /// Feed sync sonucu.
    /// </summary>
    public record SyncFeedResponse(
        int TotalInFeed,
        int NewProducts,
        int UpdatedProducts,
        int StockChangedProducts,
        int IndexedProducts,
        List<string> Errors);

    // ══════════════════════════════════════════════════════════════════════════════
    // İNDEKSLEME DTO'LARI
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Tek ürün indexleme isteği.
    /// </summary>
    public record IndexProductRequest(Guid ProductId);

    /// <summary>
    /// Toplu indexleme isteği.
    /// </summary>
    public record BatchIndexRequest(Guid CompanyId, List<Guid> ProductIds);

    /// <summary>
    /// Indexleme sonucu.
    /// </summary>
    public record IndexingResultResponse(
        int TotalProcessed,
        int SuccessCount,
        int FailedCount,
        List<string> Errors);

    // ══════════════════════════════════════════════════════════════════════════════
    // ÜRÜN DTO'LARI
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Feed senkronizasyon sağlık durumu yanıtı.
    /// </summary>
    public record FeedSyncHealthResponse(
        int TotalInFeed,
        int TotalInDb,
        int TotalEmbedded,
        int MissingInDb,
        int MissingEmbeddings,
        float SyncRatioPercent,
        string Message);

    /// <summary>
    /// Tüm ürün verilerini silme yanıtı.
    /// </summary>
    public record PurgeAllProductsResponse(
        int DeletedProducts,
        int DeletedEmbeddings,
        bool CollectionDeleted,
        string Message);

    /// <summary>
    /// Ürün oluşturma isteği.
    /// </summary>
    public record CreateProductRequest(
        string ProductCode,
        string Name,
        string? Description,
        string? ImageUrl,
        Guid? IntegrationId);

    /// <summary>
    /// Ürün güncelleme isteği.
    /// </summary>
    public record UpdateProductRequest(
        string? Name,
        string? Description,
        string? ImageUrl,
        bool? IsActive);

    /// <summary>
    /// Ürün yanıtı.
    /// </summary>
    public record ProductResponse(
        Guid Id,
        string ProductCode,
        string Name,
        string? Description,
        string? ImageUrl,
        bool IsActive,
        bool HasEmbedding,
        DateTime? LastSyncedAt,
        DateTime CreatedDate);

    // ══════════════════════════════════════════════════════════════════════════════
    // FEED SYNC JOB DTO'LARI
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Feed sync job durumu yanıtı.
    /// </summary>
    public record FeedSyncJobResponse(
        Guid JobId,
        Guid CompanyId,
        Guid? IntegrationId,
        string Status,
        float ProgressPercent,
        int TotalInFeed,
        int ProcessedCount,
        int IndexedCount,
        int NewProductCount,
        int UpdatedProductCount,
        int ErrorCount,
        List<string> Errors,
        DateTime? StartedAt,
        DateTime? CompletedAt,
        DateTime CreatedDate);

    // ══════════════════════════════════════════════════════════════════════════════
    // EKSİK ÜRÜN LİSTELEME DTO'LARI
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// DB'de olan ama embedding'i eksik ürün özeti.
    /// </summary>
    public record MissingEmbeddingProductResponse(
        Guid Id,
        string ProductCode,
        string Name,
        string? ImageUrl,
        string? Brand,
        bool IsActive,
        DateTime CreatedDate);

    /// <summary>
    /// Feed'de olup DB'de olmayan ürün özeti.
    /// </summary>
    public record MissingInDbProductResponse(
        string ProductCode,
        string Name,
        string? ImageUrl,
        string? Brand,
        string? Barcode,
        int ItemIntegrationId,
        int Stock,
        bool IsActive);
}
