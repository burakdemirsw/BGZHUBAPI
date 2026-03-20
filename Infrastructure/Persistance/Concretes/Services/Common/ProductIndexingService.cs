using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.ImageSearch;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Ürün indexleme servisi - embedding üretimi ve Qdrant'a kayıt.
    /// </summary>
    public sealed class ProductIndexingService : IProductIndexingService
    {
        private readonly IEmbeddingService _embeddingService;
        private readonly IVectorSearchService _vectorSearchService;
        private readonly IXmlFeedService _xmlFeedService;
        private readonly IProductRepository _productRepo;
        private readonly IRepository<ProductEmbedding> _embeddingRepo;
        private readonly ILogger<ProductIndexingService> _logger;

        public ProductIndexingService(
            IEmbeddingService embeddingService,
            IVectorSearchService vectorSearchService,
            IXmlFeedService xmlFeedService,
            IProductRepository productRepo,
            IRepository<ProductEmbedding> embeddingRepo,
            ILogger<ProductIndexingService> logger)
        {
            _embeddingService = embeddingService;
            _vectorSearchService = vectorSearchService;
            _xmlFeedService = xmlFeedService;
            _productRepo = productRepo;
            _embeddingRepo = embeddingRepo;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<bool> IndexProductAsync(Guid productId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var product = await _productRepo.GetByIdAsync(productId);
            if (product == null)
            {
                _logger.LogWarning("Ürün bulunamadı: {ProductId}", productId);
                return false;
            }

            if (string.IsNullOrWhiteSpace(product.ImageUrl))
            {
                _logger.LogWarning("Ürün görseli yok: {ProductId}", productId);
                return false;
            }

            try
            {
                // 1. Embedding üret
                _logger.LogDebug("Embedding üretiliyor: {ProductId}", productId);
                var embedding = await _embeddingService.GenerateEmbeddingFromUrlAsync(product.ImageUrl, ct);

                // 2. Qdrant'a kaydet
                var pointId = await _vectorSearchService.UpsertEmbeddingAsync(productId, embedding, ct);

                // 3. DB'ye embedding kaydı ekle/güncelle
                var existingEmbedding = await _embeddingRepo
                    .GetSingleAsync(e => e.ProductId == productId, tracking: true);

                if (existingEmbedding != null)
                {
                    existingEmbedding.QdrantPointId = pointId;
                    existingEmbedding.ModelVersion = _embeddingService.ModelVersion;
                    existingEmbedding.EmbeddedAt = DateTime.UtcNow;
                    existingEmbedding.UpdatedDate = DateTime.UtcNow;

                    _embeddingRepo.Update(existingEmbedding);
                }
                else
                {
                    var newEmbedding = new ProductEmbedding
                    {
                        Id = Guid.NewGuid(),
                        ProductId = productId,
                        CompanyId = product.CompanyId ?? Guid.Empty,
                        QdrantPointId = pointId,
                        EmbeddingDimension = _embeddingService.EmbeddingDimension,
                        ModelVersion = _embeddingService.ModelVersion,
                        EmbeddedAt = DateTime.UtcNow,
                        CreatedDate = DateTime.UtcNow,
                        UpdatedDate = DateTime.UtcNow
                    };

                    await _embeddingRepo.AddAsync(newEmbedding);
                }

                await _embeddingRepo.SaveChangesAsync();

                _logger.LogInformation("Ürün indexlendi: {ProductId}, PointId: {PointId}",
                    productId, pointId);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Indexleme hatası: {ProductId}", productId);
                return false;
            }
        }

        /// <inheritdoc />
        public async Task<IndexingResultResponse> IndexBatchAsync(
            IEnumerable<Guid> productIds,
            CancellationToken ct = default)
        {
            var ids = productIds.ToList();
            var errors = new List<string>();
            int successCount = 0;

            _logger.LogInformation("Batch indexleme başladı. Ürün sayısı: {Count}", ids.Count);

            // Collection'ın var olduğundan emin ol
            await _vectorSearchService.EnsureCollectionExistsAsync(ct);

            // Ürünleri ve URL'lerini al
            var products = await _productRepo
                .GetWhere(p => ids.Contains(p.Id) && !string.IsNullOrEmpty(p.ImageUrl), tracking: false)
                .ToListAsync(ct);

            if (products.Count == 0)
            {
                return new IndexingResultResponse(0, 0, 0, ["Hiç ürün bulunamadı"]);
            }

            // URL -> Products mapping (aynı URL birden fazla üründe olabilir)
            var urlToProducts = products
                .GroupBy(p => p.ImageUrl!)
                .ToDictionary(g => g.Key, g => g.ToList());

            var uniqueImageUrls = urlToProducts.Keys.ToList();

            _logger.LogInformation("Paralel embedding üretimi başlıyor. Unique URL sayısı: {Count}", uniqueImageUrls.Count);

            // Paralel olarak tüm embedding'leri üret (10 concurrent)
            var embeddings = await _embeddingService.GenerateEmbeddingsFromUrlsAsync(uniqueImageUrls, 10, ct);

            // Her embedding için Qdrant'a kaydet
            foreach (var (url, embedding) in embeddings)
            {
                if (embedding == null)
                {
                    errors.Add($"Embedding üretilemedi: {url}");
                    continue;
                }

                // Aynı URL'e sahip tüm ürünler için embedding kaydet
                var productsWithUrl = urlToProducts[url];

                foreach (var product in productsWithUrl)
                {
                    try
                    {
                        ct.ThrowIfCancellationRequested();

                        // Qdrant'a kaydet
                        var pointId = await _vectorSearchService.UpsertEmbeddingAsync(product.Id, embedding, ct);

                        // DB'ye embedding kaydı ekle
                        var existingEmbedding = await _embeddingRepo
                            .GetSingleAsync(e => e.ProductId == product.Id, tracking: true);

                        if (existingEmbedding != null)
                        {
                            existingEmbedding.QdrantPointId = pointId;
                            existingEmbedding.ModelVersion = _embeddingService.ModelVersion;
                            existingEmbedding.EmbeddedAt = DateTime.UtcNow;
                            existingEmbedding.UpdatedDate = DateTime.UtcNow;
                            _embeddingRepo.Update(existingEmbedding);
                        }
                        else
                        {
                            var newEmbedding = new ProductEmbedding
                            {
                                Id = Guid.NewGuid(),
                                ProductId = product.Id,
                                CompanyId = product.CompanyId ?? Guid.Empty,
                                QdrantPointId = pointId,
                                EmbeddingDimension = _embeddingService.EmbeddingDimension,
                                ModelVersion = _embeddingService.ModelVersion,
                                EmbeddedAt = DateTime.UtcNow,
                                CreatedDate = DateTime.UtcNow,
                                UpdatedDate = DateTime.UtcNow
                            };
                            await _embeddingRepo.AddAsync(newEmbedding);
                        }

                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"{product.Id}: {ex.Message}");
                        _logger.LogError(ex, "Qdrant kayıt hatası: {ProductId}", product.Id);
                    }
                }
            }

            // Tüm değişiklikleri kaydet
            await _embeddingRepo.SaveChangesAsync();

            _logger.LogInformation(
                "Batch indexleme tamamlandı. Başarılı: {Success}/{Total}",
                successCount, ids.Count);

            return new IndexingResultResponse(
                TotalProcessed: ids.Count,
                SuccessCount: successCount,
                FailedCount: ids.Count - successCount,
                Errors: errors);
        }

        /// <inheritdoc />
        public async Task<IndexingResultResponse> IndexAllPendingAsync(
            int batchSize = 50,
            CancellationToken ct = default)
        {
            // Embedding'i olmayan aktif ürünleri bul (LEFT JOIN ile daha verimli)
            var allEmbeddings = _embeddingRepo.GetAll(tracking: false);

            var pendingProducts = await _productRepo
                .GetWhere(p => p.IsActive && !string.IsNullOrEmpty(p.ImageUrl), tracking: false)
                .Where(p => !allEmbeddings.Any(e => e.ProductId == p.Id))
                .Select(p => p.Id)
                .Take(batchSize * 10) // Maksimum 10 batch al (memory için)
                .ToListAsync(ct);

            _logger.LogInformation("Bu turda işlenecek ürün sayısı: {Count}", pendingProducts.Count);

            if (pendingProducts.Count == 0)
            {
                return new IndexingResultResponse(0, 0, 0, []);
            }

            // Collection'ın var olduğundan emin ol
            await _vectorSearchService.EnsureCollectionExistsAsync(ct);

            var totalErrors = new List<string>();
            int totalSuccess = 0;

            // Batch'ler halinde işle
            foreach (var batch in pendingProducts.Chunk(batchSize))
            {
                ct.ThrowIfCancellationRequested();

                var result = await IndexBatchAsync(batch, ct);
                totalSuccess += result.SuccessCount;
                totalErrors.AddRange(result.Errors);

                _logger.LogInformation("Batch tamamlandı. Toplam başarılı: {Success}", totalSuccess);

                // Rate limiting için küçük bekleme
                await Task.Delay(100, ct);
            }

            return new IndexingResultResponse(
                TotalProcessed: pendingProducts.Count,
                SuccessCount: totalSuccess,
                FailedCount: pendingProducts.Count - totalSuccess,
                Errors: totalErrors);
        }

        /// <inheritdoc />
        public async Task RemoveIndexAsync(Guid productId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            // Qdrant'tan sil
            await _vectorSearchService.DeleteEmbeddingAsync(productId, ct);

            // DB'den sil
            var embedding = await _embeddingRepo
                .GetSingleAsync(e => e.ProductId == productId, tracking: true);

            if (embedding != null)
            {
                _embeddingRepo.Remove(embedding);
                await _embeddingRepo.SaveChangesAsync();
            }

            _logger.LogInformation("Index silindi: {ProductId}", productId);
        }

        /// <inheritdoc />
        public async Task<SyncFeedResponse> SyncAndIndexFeedAsync(
            string feedUrl,
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default)
        {
            // 1. Feed'i sync et
            var syncResult = await _xmlFeedService.SyncFeedAsync(feedUrl, companyId, integrationId, ct);

            // 2. Tüm bekleyen ürünleri indexle
            var indexResult = await IndexAllPendingAsync(50, ct);

            return syncResult with { IndexedProducts = indexResult.SuccessCount };
        }
    }
}
