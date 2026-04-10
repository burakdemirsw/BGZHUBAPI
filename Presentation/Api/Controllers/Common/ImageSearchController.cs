using System.Diagnostics;
using Api.Common.Models;
using Application.Constants;
using Application.DTOs.ImageSearch;
using Application.Repositories;
using Application.Services;
using Application.Services.Settings;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>
/// Görsel benzerlik arama ve ürün indexleme API'si.
/// Tüm işlemler companyId bazında ayrı Qdrant collection'ları üzerinden yapılır.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ImageSearchController : ControllerBase
{
    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorSearchService _vectorSearchService;
    private readonly IQdrantCollectionService _collectionService;
    private readonly IProductIndexingService _indexingService;
    private readonly IXmlFeedService _xmlFeedService;
    private readonly IFeedSyncJobService _feedSyncJobService;
    private readonly IProductRepository _productRepository;
    private readonly IRepository<ProductEmbedding> _embeddingRepository;
    private readonly IIntegrationUserRepository _integrationUserRepository;
    private readonly IIntegrationPropertyRepository _integrationPropertyRepository;
    private readonly ILogger<ImageSearchController> _logger;

    public ImageSearchController(
        IEmbeddingService embeddingService,
        IVectorSearchService vectorSearchService,
        IQdrantCollectionService collectionService,
        IProductIndexingService indexingService,
        IXmlFeedService xmlFeedService,
        IFeedSyncJobService feedSyncJobService,
        IProductRepository productRepository,
        IRepository<ProductEmbedding> embeddingRepository,
        IIntegrationUserRepository integrationUserRepository,
        IIntegrationPropertyRepository integrationPropertyRepository,
        ILogger<ImageSearchController> logger)
    {
        _embeddingService = embeddingService;
        _vectorSearchService = vectorSearchService;
        _collectionService = collectionService;
        _indexingService = indexingService;
        _xmlFeedService = xmlFeedService;
        _feedSyncJobService = feedSyncJobService;
        _productRepository = productRepository;
        _embeddingRepository = embeddingRepository;
        _integrationUserRepository = integrationUserRepository;
        _integrationPropertyRepository = integrationPropertyRepository;
        _logger = logger;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // GÖRSEL ARAMA ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Yüklenen görsele benzer ürünleri arar.
    /// </summary>
    /// <param name="companyId">Şirket ID.</param>
    /// <param name="image">Aranacak görsel dosyası.</param>
    /// <param name="topK">Maksimum sonuç sayısı (varsayılan: 10).</param>
    /// <param name="minSimilarity">Minimum benzerlik skoru 0-1 (varsayılan: 0.7).</param>
    [HttpPost("search")]
    public async Task<ActionResult<ApiResponse<ImageSearchResponse>>> SearchByImageAsync(
        [FromQuery] Guid companyId,
        IFormFile image,
        [FromQuery] int topK = 10,
        [FromQuery] float minSimilarity = 0.7f)
    {
        if (companyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        if (image == null || image.Length == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("Görsel dosyası gerekli."));
        }

        var collectionName = await _collectionService.GetCollectionNameAsync(companyId, "products");
        if (string.IsNullOrWhiteSpace(collectionName))
        {
            return BadRequest(ApiResponse<object>.Fail("Bu şirket için Qdrant collection bulunamadı. Önce collection oluşturun."));
        }

        var stopwatch = Stopwatch.StartNew();

        await using var stream = image.OpenReadStream();
        var embedding = await _embeddingService.GenerateEmbeddingAsync(stream);

        var results = await _vectorSearchService.SearchSimilarAsync(
            companyId, embedding, topK, minSimilarity);

        stopwatch.Stop();

        var response = new ImageSearchResponse(
            Results: results,
            TotalFound: results.Count(),
            SearchDurationMs: (float)stopwatch.Elapsed.TotalMilliseconds);

        _logger.LogInformation(
            "Görsel arama tamamlandı. CompanyId: {CompanyId}, Bulunan: {Count}, Süre: {Duration}ms",
            companyId, response.TotalFound, response.SearchDurationMs);

        return Ok(ApiResponse<ImageSearchResponse>.Success(response));
    }

    /// <summary>
    /// URL'deki görsele benzer ürünleri arar.
    /// </summary>
    [HttpPost("search-by-url")]
    public async Task<ActionResult<ApiResponse<ImageSearchResponse>>> SearchByUrlAsync([FromBody] ImageSearchByUrlRequest request)
    {
        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        if (string.IsNullOrWhiteSpace(request.ImageUrl))
        {
            return BadRequest(ApiResponse<object>.Fail("Görsel URL'i gerekli."));
        }

        var collectionName = await _collectionService.GetCollectionNameAsync(request.CompanyId, "products");
        if (string.IsNullOrWhiteSpace(collectionName))
        {
            return BadRequest(ApiResponse<object>.Fail("Bu şirket için Qdrant collection bulunamadı. Önce collection oluşturun."));
        }

        var stopwatch = Stopwatch.StartNew();

        var embedding = await _embeddingService.GenerateEmbeddingFromUrlAsync(request.ImageUrl);

        var results = await _vectorSearchService.SearchSimilarAsync(
            request.CompanyId, embedding, request.TopK, request.MinSimilarity);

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
    /// Ürünün bağlı olduğu şirketin Qdrant collection'ı yoksa hata döner.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("index/{productId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> IndexProductAsync(Guid productId)
    {
        var product = await _productRepository.GetByIdAsync(productId);
        if (product is null)
        {
            return BadRequest(ApiResponse<object>.Fail("Ürün bulunamadı."));
        }

        var companyId = product.CompanyId ?? Guid.Empty;
        if (companyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("Ürünün CompanyId bilgisi eksik."));
        }

        var collectionName = await _collectionService.GetCollectionNameAsync(companyId, "products");
        if (string.IsNullOrWhiteSpace(collectionName))
        {
            return BadRequest(ApiResponse<object>.Fail("Bu şirket için Qdrant collection bulunamadı. Önce setup-collection ile collection oluşturun."));
        }

        var success = await _indexingService.IndexProductAsync(productId);

        if (!success)
        {
            return BadRequest(ApiResponse<object>.Fail("Ürün indexlenemedi. Görsel URL'i kontrol edin."));
        }

        return Ok(ApiResponse<object>.Success(new { ProductId = productId, CompanyId = companyId, Indexed = true }));
    }

    /// <summary>
    /// Birden fazla ürünü toplu indexler.
    /// Şirketin Qdrant collection'ı yoksa hata döner.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("index-batch")]
    public async Task<ActionResult<ApiResponse<IndexingResultResponse>>> IndexBatchAsync([FromBody] BatchIndexRequest request)
    {
        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        if (request.ProductIds == null || request.ProductIds.Count == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("En az bir ürün ID'si gerekli."));
        }

        var collectionName = await _collectionService.GetCollectionNameAsync(request.CompanyId, "products");
        if (string.IsNullOrWhiteSpace(collectionName))
        {
            return BadRequest(ApiResponse<object>.Fail("Bu şirket için Qdrant collection bulunamadı. Önce setup-collection ile collection oluşturun."));
        }

        var result = await _indexingService.IndexBatchAsync(request.ProductIds);

        return Ok(ApiResponse<IndexingResultResponse>.Success(result));
    }

    /// <summary>
    /// Embedding'i olmayan tüm ürünleri indexler.
    /// Şirketin Qdrant collection'ı yoksa hata döner.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("index-all-pending")]
    public async Task<ActionResult<ApiResponse<IndexingResultResponse>>> IndexAllPendingAsync(
        [FromQuery] Guid companyId,
        [FromQuery] int batchSize = 50)
    {
        if (companyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        var collectionName = await _collectionService.GetCollectionNameAsync(companyId, "products");
        if (string.IsNullOrWhiteSpace(collectionName))
        {
            return BadRequest(ApiResponse<object>.Fail("Bu şirket için Qdrant collection bulunamadı. Önce setup-collection ile collection oluşturun."));
        }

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
    /// Şirketin Qdrant collection'ı yoksa hata döner.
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

        var collectionName = await _collectionService.GetCollectionNameAsync(request.CompanyId, "products");
        if (string.IsNullOrWhiteSpace(collectionName))
        {
            return BadRequest(ApiResponse<object>.Fail("Bu şirket için Qdrant collection bulunamadı. Önce setup-collection ile collection oluşturun."));
        }

        var result = await _indexingService.SyncAndIndexFeedAsync(request.FeedUrl, request.CompanyId, request.IntegrationId);

        return Ok(ApiResponse<SyncFeedResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // ENTEGRASYON PANELİ ENDPOİNTLERİ (Admin Only)
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Feed ile sistemi karşılaştırarak senkronizasyon sağlık durumunu döner.
    /// Xml_Url, IntegrationProperty tablosundan çözümlenir.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("feed-health")]
    public async Task<ActionResult<ApiResponse<FeedSyncHealthResponse>>> GetFeedSyncHealthAsync([FromBody] FeedSyncHealthRequest request)
    {
        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        if (request.IntegrationId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("IntegrationId gerekli."));
        }

        var integrationUser = await _integrationUserRepository.GetSingleAsync(
            iu => iu.IntegrationId == request.IntegrationId
                  && iu.CompanyId == request.CompanyId
                  && !iu.IsBlocked,
            tracking: false);

        if (integrationUser is null)
            throw AppErrors.IntegrationConnectionNotFound;

        var xmlUrlKey = IntegrationConstants.IntegrationPropertyKey.XmlUrl.ToKey();

        var property = await _integrationPropertyRepository.GetSingleAsync(
            p => p.IntegrationUserId == integrationUser.Id
                 && p.CompanyId == request.CompanyId
                 && p.Key == xmlUrlKey
                 && !p.IsBlocked,
            tracking: false);

        if (property is null || string.IsNullOrWhiteSpace(property.Value))
            throw AppErrors.IntegrationPropertyXmlUrlNotFound;

        var result = await _xmlFeedService.GetFeedSyncHealthAsync(
            property.Value, request.CompanyId, integrationUser.Id);

        return Ok(ApiResponse<FeedSyncHealthResponse>.Success(result));
    }

    /// <summary>
    /// Eksik ürünleri arka planda senkronize eder ve indexler.
    /// İşlem uzun sürdüğünden job olarak başlatılır, ilerleme sync-job-status endpoint'inden takip edilir.
    /// Xml_Url, IntegrationProperty tablosundan çözümlenir.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("sync-and-report")]
    public async Task<ActionResult<ApiResponse<FeedSyncJobResponse>>> SyncAndReportAsync([FromBody] FeedSyncHealthRequest request)
    {
        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        if (request.IntegrationId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("IntegrationId gerekli."));
        }

        var integrationUser = await _integrationUserRepository.GetSingleAsync(
            iu => iu.IntegrationId == request.IntegrationId
                  && iu.CompanyId == request.CompanyId
                  && !iu.IsBlocked,
            tracking: false);

        if (integrationUser is null)
            throw AppErrors.IntegrationConnectionNotFound;

        var xmlUrlKey = IntegrationConstants.IntegrationPropertyKey.XmlUrl.ToKey();

        var property = await _integrationPropertyRepository.GetSingleAsync(
            p => p.IntegrationUserId == integrationUser.Id
                 && p.CompanyId == request.CompanyId
                 && p.Key == xmlUrlKey
                 && !p.IsBlocked,
            tracking: false);

        if (property is null || string.IsNullOrWhiteSpace(property.Value))
            throw AppErrors.IntegrationPropertyXmlUrlNotFound;

        // Collection yoksa otomatik oluştur, varsa dokunma
        await _collectionService.GetOrCreateCollectionAsync(
            request.CompanyId, "products", _embeddingService.EmbeddingDimension);

        // Arka planda sync+index job'ı başlat
        var jobResponse = await _feedSyncJobService.StartSyncJobAsync(
            request.CompanyId, request.IntegrationId, integrationUser.Id, property.Value);

        return Ok(ApiResponse<FeedSyncJobResponse>.Success(jobResponse));
    }

    /// <summary>
    /// CompanyId bazında aktif/son sync job durumunu döner.
    /// İlerleme oranı, işlenen ürün sayısı ve hata bilgileri burada görüntülenir.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("sync-job-status")]
    public async Task<ActionResult<ApiResponse<FeedSyncJobResponse>>> GetSyncJobStatusAsync([FromBody] FeedSyncHealthRequest request)
    {
        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        if (request.IntegrationId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("IntegrationId gerekli."));
        }

        var jobResponse = await _feedSyncJobService.GetLatestJobAsync(
            request.CompanyId, request.IntegrationId);

        if (jobResponse is null)
        {
            return BadRequest(ApiResponse<object>.Fail("Bu firma için aktif veya tamamlanmış sync job bulunamadı."));
        }

        return Ok(ApiResponse<FeedSyncJobResponse>.Success(jobResponse));
    }

    /// <summary>
    /// Tüm ürün bilgilerini DB'den ve Qdrant'tan siler.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("purge-all")]
    public async Task<ActionResult<ApiResponse<PurgeAllProductsResponse>>> PurgeAllProductsAsync([FromBody] FeedSyncHealthRequest request)
    {
        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        if (request.IntegrationId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("IntegrationId gerekli."));
        }

        var integrationUser = await _integrationUserRepository.GetSingleAsync(
            iu => iu.IntegrationId == request.IntegrationId
                  && iu.CompanyId == request.CompanyId
                  && !iu.IsBlocked,
            tracking: false);

        if (integrationUser is null)
            throw AppErrors.IntegrationConnectionNotFound;

        var result = await _indexingService.PurgeAllProductsAsync(
            request.CompanyId, integrationUser.Id);

        return Ok(ApiResponse<PurgeAllProductsResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // EKSİK ÜRÜN LİSTELEME ENDPOİNTLERİ (Admin Only)
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// DB'de olup embedding'i eksik olan ürünleri sayfalı olarak döner.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("missing-embeddings")]
    public async Task<ActionResult<ApiResponse<object>>> GetMissingEmbeddingsAsync(
        [FromBody] FeedSyncHealthRequest request,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        if (request.IntegrationId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("IntegrationId gerekli."));
        }

        var integrationUser = await _integrationUserRepository.GetSingleAsync(
            iu => iu.IntegrationId == request.IntegrationId
                  && iu.CompanyId == request.CompanyId
                  && !iu.IsBlocked,
            tracking: false);

        if (integrationUser is null)
            throw AppErrors.IntegrationConnectionNotFound;

        // DB'deki embedding'li ürün ID'lerini al
        var embeddedProductIds = await _embeddingRepository
            .GetWhere(e => e.CompanyId == request.CompanyId, tracking: false)
            .Select(e => e.ProductId)
            .ToListAsync();

        var embeddedSet = new HashSet<Guid>(embeddedProductIds);

        // Embedding'i olmayan ürünleri sorgula
        var query = _productRepository
            .GetWhere(
                p => p.CompanyId == request.CompanyId
                     && p.IntegrationUserId == integrationUser.Id
                     && !embeddedSet.Contains(p.Id),
                tracking: false)
            .OrderByDescending(p => p.CreatedDate);

        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new MissingEmbeddingProductResponse(
                p.Id,
                p.ProductCode,
                p.Name,
                p.ImageUrl,
                p.Brand,
                p.IsActive,
                p.CreatedDate))
            .ToListAsync();

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        return Ok(ApiResponse<object>.Success(new
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        }));
    }

    /// <summary>
    /// Feed'de olup DB'de olmayan (eksik) ürünleri sayfalı olarak döner.
    /// Xml_Url, IntegrationProperty tablosundan çözümlenir.
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("missing-in-db")]
    public async Task<ActionResult<ApiResponse<object>>> GetMissingInDbAsync(
        [FromBody] FeedSyncHealthRequest request,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        if (request.CompanyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        if (request.IntegrationId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("IntegrationId gerekli."));
        }

        var integrationUser = await _integrationUserRepository.GetSingleAsync(
            iu => iu.IntegrationId == request.IntegrationId
                  && iu.CompanyId == request.CompanyId
                  && !iu.IsBlocked,
            tracking: false);

        if (integrationUser is null)
            throw AppErrors.IntegrationConnectionNotFound;

        var xmlUrlKey = IntegrationConstants.IntegrationPropertyKey.XmlUrl.ToKey();

        var property = await _integrationPropertyRepository.GetSingleAsync(
            p => p.IntegrationUserId == integrationUser.Id
                 && p.CompanyId == request.CompanyId
                 && p.Key == xmlUrlKey
                 && !p.IsBlocked,
            tracking: false);

        if (property is null || string.IsNullOrWhiteSpace(property.Value))
            throw AppErrors.IntegrationPropertyXmlUrlNotFound;

        // Feed'den ürünleri al
        var feedProducts = (await _xmlFeedService.ParseFeedAsync(
            property.Value, request.CompanyId, integrationUser.Id)).ToList();

        // DB'deki mevcut barkodları al
        var existingBarcodes = await _productRepository
            .GetWhere(
                p => p.CompanyId == request.CompanyId
                     && p.IntegrationUserId == integrationUser.Id
                     && !string.IsNullOrEmpty(p.Barcode),
                tracking: false)
            .Select(p => p.Barcode!)
            .ToListAsync();

        var existingBarcodeSet = new HashSet<string>(existingBarcodes, StringComparer.OrdinalIgnoreCase);

        // DB'deki mevcut ItemIntegrationId'leri al
        var existingIntegrationIds = await _productRepository
            .GetWhere(
                p => p.CompanyId == request.CompanyId
                     && p.IntegrationUserId == integrationUser.Id
                     && p.ItemIntegrationId != 0,
                tracking: false)
            .Select(p => p.ItemIntegrationId)
            .ToListAsync();

        var existingIntIdSet = new HashSet<int>(existingIntegrationIds);

        // Feed'de olup DB'de olmayan ürünleri filtrele
        var missingProducts = feedProducts
            .Where(fp =>
            {
                // ItemIntegrationId ile kontrol
                if (fp.ItemIntegrationId != 0)
                    return !existingIntIdSet.Contains(fp.ItemIntegrationId);

                // Barcode ile kontrol
                if (!string.IsNullOrEmpty(fp.Barcode))
                    return !existingBarcodeSet.Contains(fp.Barcode);

                // Ne ID ne barcode var - eksik kabul et
                return true;
            })
            .ToList();

        var totalCount = missingProducts.Count;
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        var items = missingProducts
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(fp => new MissingInDbProductResponse(
                fp.ProductCode,
                fp.Name,
                fp.ImageUrl,
                fp.Brand,
                fp.Barcode,
                fp.ItemIntegrationId,
                fp.Stock,
                fp.IsActive))
            .ToList();

        return Ok(ApiResponse<object>.Success(new
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        }));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // DURUM ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Qdrant collection'ını oluşturur (ilk kurulum için).
    /// </summary>
    [Authorize(AuthenticationSchemes = "Admin")]
    [HttpPost("setup-collection")]
    public async Task<ActionResult<ApiResponse<object>>> SetupCollectionAsync([FromQuery] Guid companyId)
    {
        if (companyId == Guid.Empty)
        {
            return BadRequest(ApiResponse<object>.Fail("CompanyId gerekli."));
        }

        await _vectorSearchService.EnsureCollectionExistsAsync(companyId);

        return Ok(ApiResponse<object>.Success(new { Message = "Collection hazır." }));
    }

    /// <summary>
    /// Sistem durumunu döner.
    /// </summary>
    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<object>>> GetStatusAsync([FromQuery] Guid companyId)
    {
        var vectorCount = companyId != Guid.Empty
            ? await _vectorSearchService.GetVectorCountAsync(companyId)
            : 0UL;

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
    
