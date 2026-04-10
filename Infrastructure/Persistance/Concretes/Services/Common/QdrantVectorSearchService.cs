using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.ImageSearch;
using Application.Repositories;
using Application.Services;
using Application.Services.Settings;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Qdrant Cloud ile vektör arama servisi.
    /// Tüm işlemler companyId bazında ayrı collection'lar üzerinden yapılır.
    /// Bağlantı ayarları veritabanındaki QdrantSettings tablosundan okunur.
    /// </summary>
    public sealed class QdrantVectorSearchService : IVectorSearchService
    {
        private const string ProductsCollectionType = "products";

        private readonly IQdrantSettingRepository _qdrantSettingRepo;
        private readonly IQdrantCollectionService _collectionService;
        private readonly IProductRepository _productRepo;
        private readonly IRepository<ProductEmbedding> _embeddingRepo;
        private readonly ILogger<QdrantVectorSearchService> _logger;

        public QdrantVectorSearchService(
            IQdrantSettingRepository qdrantSettingRepo,
            IQdrantCollectionService collectionService,
            IProductRepository productRepo,
            IRepository<ProductEmbedding> embeddingRepo,
            ILogger<QdrantVectorSearchService> logger)
        {
            _qdrantSettingRepo = qdrantSettingRepo;
            _collectionService = collectionService;
            _productRepo = productRepo;
            _embeddingRepo = embeddingRepo;
            _logger = logger;
        }

        private async Task<QdrantClient> CreateClientAsync(CancellationToken ct)
        {
            var setting = await _qdrantSettingRepo
                .GetWhere(s => s.IsActive && !s.IsBlocked, tracking: false)
                .FirstOrDefaultAsync(ct)
                ?? throw new InvalidOperationException(
                    "Aktif Qdrant ayarı bulunamadı. Lütfen QdrantSettings tablosuna bir kayıt ekleyin.");

            return new QdrantClient(
                host: setting.Host,
                port: setting.Port,
                https: setting.UseHttps,
                apiKey: setting.ApiKey);
        }

        private async Task<string> ResolveCollectionNameAsync(Guid companyId, CancellationToken ct)
        {
            var collectionName = await _collectionService.GetCollectionNameAsync(companyId, ProductsCollectionType, ct);

            if (string.IsNullOrWhiteSpace(collectionName))
            {
                // Collection yoksa oluştur
                var result = await _collectionService.GetOrCreateCollectionAsync(companyId, ProductsCollectionType, ct: ct);
                collectionName = result.CollectionName;
            }

            return collectionName;
        }

        /// <inheritdoc />
        public async Task<IEnumerable<SimilarProductResponse>> SearchSimilarAsync(
            Guid companyId,
            float[] queryEmbedding,
            int topK = 10,
            float minSimilarity = 0.7f,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(queryEmbedding);
            ct.ThrowIfCancellationRequested();

            _logger.LogDebug("Vector search başlatıldı. CompanyId: {CompanyId}, TopK: {TopK}, MinSim: {MinSim}",
                companyId, topK, minSimilarity);

            var client = await CreateClientAsync(ct);
            var collectionName = await ResolveCollectionNameAsync(companyId, ct);

            var searchResult = await client.SearchAsync(
                collectionName: collectionName,
                vector: queryEmbedding,
                limit: (ulong)topK,
                scoreThreshold: minSimilarity,
                cancellationToken: ct);

            if (!searchResult.Any())
            {
                _logger.LogDebug("Benzer ürün bulunamadı. CompanyId: {CompanyId}", companyId);
                return [];
            }

            // Qdrant'tan gelen ProductId'leri al
            var productIds = searchResult
                .Where(r => r.Payload.TryGetValue("product_id", out var val) && val.StringValue != null)
                .Select(r => Guid.Parse(r.Payload["product_id"].StringValue))
                .ToList();

            // DB'den ürün bilgilerini çek
            var products = await _productRepo
                .GetWhere(p => productIds.Contains(p.Id), tracking: false)
                .ToDictionaryAsync(p => p.Id, ct);

            // Sonuçları birleştir
            var results = searchResult
                .Where(r => r.Payload.TryGetValue("product_id", out _))
                .Select(r =>
                {
                    var productId = Guid.Parse(r.Payload["product_id"].StringValue);
                    if (!products.TryGetValue(productId, out var product))
                    {
                        return null;
                    }

                    return new SimilarProductResponse(
                        ProductId: productId,
                        ProductCode: product.ProductCode,
                        Name: product.Name,
                        ImageUrl: product.ImageUrl,
                        ProductUrl: product.ProductUrl,
                        Brand: product.Brand,
                        Price: product.Price,
                        SalePrice: product.SalePrice,
                        Currency: product.Currency,
                        SimilarityScore: r.Score);
                })
                .Where(r => r != null)
                .Cast<SimilarProductResponse>()
                .ToList();

            _logger.LogDebug("Vector search tamamlandı. CompanyId: {CompanyId}, Bulunan: {Count}", companyId, results.Count);

            return results;
        }

        /// <inheritdoc />
        public async Task<Guid> UpsertEmbeddingAsync(
            Guid companyId,
            Guid productId,
            float[] embedding,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(embedding);
            ct.ThrowIfCancellationRequested();

            var pointId = Guid.NewGuid();
            var client = await CreateClientAsync(ct);
            var collectionName = await ResolveCollectionNameAsync(companyId, ct);

            // Önce mevcut point'i sil (varsa)
            await DeleteEmbeddingAsync(companyId, productId, ct);

            // Yeni point ekle
            var point = new PointStruct
            {
                Id = new PointId { Uuid = pointId.ToString() },
                Vectors = embedding,
                Payload =
                {
                    ["product_id"] = productId.ToString(),
                    ["company_id"] = companyId.ToString(),
                    ["created_at"] = DateTime.UtcNow.ToString("O")
                }
            };

            await client.UpsertAsync(
                collectionName: collectionName,
                points: [point],
                cancellationToken: ct);

            _logger.LogDebug("Embedding eklendi. CompanyId: {CompanyId}, ProductId: {ProductId}, PointId: {PointId}",
                companyId, productId, pointId);

            return pointId;
        }

        /// <inheritdoc />
        public async Task DeleteEmbeddingAsync(Guid companyId, Guid productId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var collectionName = await _collectionService.GetCollectionNameAsync(companyId, ProductsCollectionType, ct);
            if (string.IsNullOrWhiteSpace(collectionName)) return;

            var client = await CreateClientAsync(ct);

            // Payload filter ile sil
            var filter = new Filter
            {
                Must =
                {
                    new Condition
                    {
                        Field = new FieldCondition
                        {
                            Key = "product_id",
                            Match = new Match { Keyword = productId.ToString() }
                        }
                    }
                }
            };

            await client.DeleteAsync(
                collectionName: collectionName,
                filter: filter,
                cancellationToken: ct);

            _logger.LogDebug("Embedding silindi. CompanyId: {CompanyId}, ProductId: {ProductId}", companyId, productId);
        }

        /// <inheritdoc />
        public async Task EnsureCollectionExistsAsync(Guid companyId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            // GetOrCreate hem Qdrant'ta hem DB'de oluşturur
            await _collectionService.GetOrCreateCollectionAsync(companyId, ProductsCollectionType, ct: ct);

            _logger.LogDebug("Collection kontrol edildi/oluşturuldu. CompanyId: {CompanyId}", companyId);
        }

        /// <inheritdoc />
        public async Task<ulong> GetVectorCountAsync(Guid companyId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var collectionName = await _collectionService.GetCollectionNameAsync(companyId, ProductsCollectionType, ct);
            if (string.IsNullOrWhiteSpace(collectionName)) return 0;

            var client = await CreateClientAsync(ct);
            var collectionInfo = await client.GetCollectionInfoAsync(collectionName, ct);
            return collectionInfo.PointsCount;
        }

        /// <inheritdoc />
        public async Task DeleteCollectionAsync(Guid companyId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            await _collectionService.DeleteCollectionAsync(companyId, ProductsCollectionType, ct);

            _logger.LogInformation("Şirket collection silindi. CompanyId: {CompanyId}", companyId);
        }
    }
}
