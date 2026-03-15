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
    /// XML feed'den parse edilen ürün (Google Shopping formatı).
    /// </summary>
    public record XmlProductDto(
        string ProductCode,           // g:id
        string Name,                  // g:title
        string? Description,          // description
        string? ImageUrl,             // g:image_link
        string? ProductUrl,           // g:link
        string? Brand,                // g:brand
        string? Category,             // g:google_product_category
        decimal? Price,               // g:price
        decimal? SalePrice,           // g:sale_price
        string? Currency,             // Para birimi (price'tan parse)
        string? Availability,         // g:availability
        string? Condition,            // g:condition
        string? ItemGroupId,          // g:item_group_id
        string? Color,                // additional_variant_attribute (Renk)
        string? Size,                 // additional_variant_attribute (Beden)
        List<string>? AdditionalImages, // g:additional_image_link
        string ContentHash);

    /// <summary>
    /// Feed sync isteği.
    /// </summary>
    public record SyncFeedRequest(
        string FeedUrl,
        Guid? IntegrationId = null);

    /// <summary>
    /// Feed sync sonucu.
    /// </summary>
    public record SyncFeedResponse(
        int TotalInFeed,
        int NewProducts,
        int UpdatedProducts,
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
    public record BatchIndexRequest(List<Guid> ProductIds);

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
}
