using System.Diagnostics;
using Api.Common.Models;
using Application.DTOs.ImageSearch;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Görsel benzerlik arama ve ürün indexleme API'si.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ImageSearchController : ControllerBase
{
    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorSearchService _vectorSearchService;
    private readonly IProductIndexingService _indexingService;
    private readonly IXmlFeedService _xmlFeedService;
    private readonly ILogger<ImageSearchController> _logger;
 
    public ImageSearchController(
        IEmbeddingService embeddingService,
        IVectorSearchService vectorSearchService,
        IProductIndexingService indexingService,
        IXmlFeedService xmlFeedService,
        ILogger<ImageSearchController> logger)
    {
        _embeddingService = embeddingService;
        _vectorSearchService = vectorSearchService;
        _indexingService = indexingService;
        _xmlFeedService = xmlFeedService;
        _logger = logger;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // GÖRSEL ARAMA ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Yüklenen görsele benzer ürünleri arar.
    /// </summary>
    /// <param name="image">Aranacak görsel dosyası.</param>
    /// <param name="topK">Maksimum sonuç sayısı (varsayılan: 10).</param>
    /// <param name="minSimilarity">Minimum benzerlik skoru 0-1 (varsayılan: 0.7).</param>
    [HttpPost("search")]
    public async Task<ActionResult<ApiResponse<ImageSearchResponse>>> SearchByImageAsync(
        IFormFile image,
        [FromQuery] int topK = 10,
        [FromQuery] float minSimilarity = 0.7f)
    {
        if (image == null || image.Length == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("Görsel dosyası gerekli."));
        }

        var stopwatch = Stopwatch.StartNew();

        await using var stream = image.OpenReadStream();
        var embedding = await _embeddingService.GenerateEmbeddingAsync(stream);

        var results = await _vectorSearchService.SearchSimilarAsync(
            embedding, topK, minSimilarity);

        stopwatch.Stop();

        var response = new ImageSearchResponse(
            Results: results,
            TotalFound: results.Count(),
            SearchDurationMs: (float)stopwatch.Elapsed.TotalMilliseconds);

        _logger.LogInformation(
            "Görsel arama tamamlandı. Bulunan: {Count}, Süre: {Duration}ms",
            response.TotalFound, response.SearchDurationMs);

        return Ok(ApiResponse<ImageSearchResponse>.Success(response));
    }

    /// <summary>
    /// URL'deki görsele benzer ürünleri arar.
    /// </summary>
    [HttpPost("search-by-url")]
    public async Task<ActionResult<ApiResponse<ImageSearchResponse>>> SearchByUrlAsync([FromBody] ImageSearchByUrlRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ImageUrl))
        {
            return BadRequest(ApiResponse<object>.Fail("Görsel URL'i gerekli."));
        }

        var stopwatch = Stopwatch.StartNew();

        var embedding = await _embeddingService.GenerateEmbeddingFromUrlAsync(request.ImageUrl);

        var results = await _vectorSearchService.SearchSimilarAsync(
            embedding, request.TopK, request.MinSimilarity);

        stopwatch.Stop();

        var response = new ImageSearchResponse(
            Results: results,
            TotalFound: results.Count(),
            SearchDurationMs: (float)stopwatch.Elapsed.TotalMilliseconds);

        return Ok(ApiResponse<ImageSearchResponse>.Success(response));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // İNDEKSLEME ENDPOİNTLERİ (Admin Only)
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Tek ürünü indexler (embedding üretir ve Qdrant'a kaydeder).
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("index/{productId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> IndexProductAsync(Guid productId)
    {
        var success = await _indexingService.IndexProductAsync(productId);

        if (!success)
        {
            return BadRequest(ApiResponse<object>.Fail("Ürün indexlenemedi. Görsel URL'i kontrol edin."));
        }

        return Ok(ApiResponse<object>.Success(new { ProductId = productId, Indexed = true }));
    }

    /// <summary>
    /// Birden fazla ürünü toplu indexler.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("index-batch")]
    public async Task<ActionResult<ApiResponse<IndexingResultResponse>>> IndexBatchAsync([FromBody] BatchIndexRequest request)
    {
        if (request.ProductIds == null || request.ProductIds.Count == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("En az bir ürün ID'si gerekli."));
        }

        var result = await _indexingService.IndexBatchAsync(request.ProductIds);

        return Ok(ApiResponse<IndexingResultResponse>.Success(result));
    }

    /// <summary>
    /// Embedding'i olmayan tüm ürünleri indexler.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("index-all-pending")]
    public async Task<ActionResult<ApiResponse<IndexingResultResponse>>> IndexAllPendingAsync([FromQuery] int batchSize = 50)
    {
        var result = await _indexingService.IndexAllPendingAsync(batchSize);
        return Ok(ApiResponse<IndexingResultResponse>.Success(result));
    }

    /// <summary>
    /// Ürün index'ini siler.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("remove-index/{productId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> RemoveIndexAsync(Guid productId)
    {
        await _indexingService.RemoveIndexAsync(productId);

        return Ok(ApiResponse<object>.NoContent("Index başarıyla silindi."));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // XML FEED SENKRONİZASYON ENDPOİNTLERİ (Admin Only)
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// XML feed'den ürünleri senkronize eder.
    /// Unique key: CompanyId + Barcode veya CompanyId + ItemIntegrationId
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("sync-feed")]
    public async Task<ActionResult<ApiResponse<SyncFeedResponse>>> SyncFeedAsync([FromBody] SyncFeedRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FeedUrl))
        {
            return BadRequest(ApiResponse<object>.Fail("Feed URL'i gerekli."));
        }

        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        var result = await _xmlFeedService.SyncFeedAsync(request.FeedUrl, request.CompanyId, request.IntegrationId);

        return Ok(ApiResponse<SyncFeedResponse>.Success(result));
    }

    /// <summary>
    /// XML feed'den ürünleri senkronize eder VE indexler (tam pipeline).
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("sync-and-index")]
    public async Task<ActionResult<ApiResponse<SyncFeedResponse>>> SyncAndIndexAsync([FromBody] SyncFeedRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FeedUrl))
        {
            return BadRequest(ApiResponse<object>.Fail("Feed URL'i gerekli."));
        }

        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        var result = await _indexingService.SyncAndIndexFeedAsync(request.FeedUrl, request.CompanyId, request.IntegrationId);

        return Ok(ApiResponse<SyncFeedResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // DURUM ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Qdrant collection'ını oluşturur (ilk kurulum için).
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("setup-collection")]
    public async Task<ActionResult<ApiResponse<object>>> SetupCollectionAsync()
    {
        await _vectorSearchService.EnsureCollectionExistsAsync();

        return Ok(ApiResponse<object>.Success(new { Message = "Collection hazır." }));
    }

    /// <summary>
    /// Sistem durumunu döner.
    /// </summary>
    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<object>>> GetStatusAsync()
    {
        var vectorCount = await _vectorSearchService.GetVectorCountAsync();

        var status = new
        {
            EmbeddingModel = _embeddingService.ModelVersion,
            EmbeddingDimension = _embeddingService.EmbeddingDimension,
            VectorCount = vectorCount,
            Healthy = true
        };

        return Ok(ApiResponse<object>.Success(status));
    }
}
    
