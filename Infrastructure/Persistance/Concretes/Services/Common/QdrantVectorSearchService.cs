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
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Qdrant Cloud ile vektör arama servisi.
    /// Bağlantı ayarları veritabanındaki QdrantSettings tablosundan okunur.
    /// </summary>
    public sealed class QdrantVectorSearchService : IVectorSearchService
    {
        private readonly IQdrantSettingRepository _qdrantSettingRepo;
        private readonly IProductRepository _productRepo;
        private readonly IRepository<ProductEmbedding> _embeddingRepo;
        private readonly ILogger<QdrantVectorSearchService> _logger;

        public QdrantVectorSearchService(
            IQdrantSettingRepository qdrantSettingRepo,
            IProductRepository productRepo,
            IRepository<ProductEmbedding> embeddingRepo,
            ILogger<QdrantVectorSearchService> logger)
        {
            _qdrantSettingRepo = qdrantSettingRepo;
            _productRepo = productRepo;
            _embeddingRepo = embeddingRepo;
            _logger = logger;
        }

        private async Task<(QdrantClient client, string collectionName, int embeddingDimension)> GetClientAsync()
        {
            var setting = await _qdrantSettingRepo
                .GetWhere(s => s.IsActive && !s.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            if (setting is null)
                throw new InvalidOperationException("Aktif Qdrant ayarı bulunamadı. Lütfen QdrantSettings tablosuna bir kayıt ekleyin.");

            var client = new QdrantClient(
                host: setting.Host,
                port: setting.Port,
                https: setting.UseHttps,
                apiKey: setting.ApiKey);

            _logger.LogInformation("Qdrant client initialized: {Host}:{Port}, Collection: {Collection}",
                setting.Host, setting.Port, setting.CollectionName);

            return (client, setting.CollectionName, setting.EmbeddingDimension);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<SimilarProductResponse>> SearchSimilarAsync(
            float[] queryEmbedding,
            int topK = 10,
            float minSimilarity = 0.7f,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(queryEmbedding);
            ct.ThrowIfCancellationRequested();

            _logger.LogDebug("Vector search başlatıldı. TopK: {TopK}, MinSim: {MinSim}",
                topK, minSimilarity);

            var (client, collectionName, _) = await GetClientAsync();

            var searchResult = await client.SearchAsync(
                collectionName: collectionName,
                vector: queryEmbedding,
                limit: (ulong)topK,
                scoreThreshold: minSimilarity,
                cancellationToken: ct);

            if (!searchResult.Any())
            {
                _logger.LogDebug("Benzer ürün bulunamadı");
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

            _logger.LogDebug("Vector search tamamlandı. Bulunan: {Count}", results.Count);

            return results;
        }

        /// <inheritdoc />
        public async Task<Guid> UpsertEmbeddingAsync(
            Guid productId,
            float[] embedding,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(embedding);
            ct.ThrowIfCancellationRequested();

            var pointId = Guid.NewGuid();
            var (client, collectionName, _) = await GetClientAsync();

            // Önce mevcut point'i sil (varsa)
            await DeleteEmbeddingAsync(productId, ct);

            // Yeni point ekle
            var point = new PointStruct
            {
                Id = new PointId { Uuid = pointId.ToString() },
                Vectors = embedding,
                Payload =
                {
                    ["product_id"] = productId.ToString(),
                    ["created_at"] = DateTime.Now.ToString("O")
                }
            };

            await client.UpsertAsync(
                collectionName: collectionName,
                points: [point],
                cancellationToken: ct);

            _logger.LogDebug("Embedding eklendi. ProductId: {ProductId}, PointId: {PointId}",
                productId, pointId);

            return pointId;
        }

        /// <inheritdoc />
        public async Task DeleteEmbeddingAsync(Guid productId, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var (client, collectionName, _) = await GetClientAsync();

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

            _logger.LogDebug("Embedding silindi. ProductId: {ProductId}", productId);
        }

        /// <inheritdoc />
        public async Task EnsureCollectionExistsAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var (client, collectionName, embeddingDimension) = await GetClientAsync();

            var collections = await client.ListCollectionsAsync(ct);

            if (collections.Any(c => c == collectionName))
            {
                _logger.LogDebug("Collection zaten mevcut: {Collection}", collectionName);
                return;
            }

            // Collection oluştur
            await client.CreateCollectionAsync(
                collectionName: collectionName,
                vectorsConfig: new VectorParams
                {
                    Size = (ulong)embeddingDimension,
                    Distance = Distance.Cosine
                },
                cancellationToken: ct);

            // Payload index oluştur (product_id için)
            await client.CreatePayloadIndexAsync(
                collectionName: collectionName,
                fieldName: "product_id",
                schemaType: PayloadSchemaType.Keyword,
                cancellationToken: ct);

            _logger.LogInformation("Collection oluşturuldu: {Collection}, Dimension: {Dim}",
                collectionName, embeddingDimension);
        }

        /// <inheritdoc />
        public async Task<ulong> GetVectorCountAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var (client, collectionName, _) = await GetClientAsync();

            var collectionInfo = await client.GetCollectionInfoAsync(collectionName, ct);
            return collectionInfo.PointsCount;
        }

        /// <inheritdoc />
        public async Task DeleteCollectionAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var (client, collectionName, _) = await GetClientAsync();

            var collections = await client.ListCollectionsAsync(ct);

            if (collections.Any(c => c == collectionName))
            {
                await client.DeleteCollectionAsync(collectionName, cancellationToken: ct);
                _logger.LogInformation("Qdrant collection silindi: {Collection}", collectionName);
            }
            else
            {
                _logger.LogInformation("Qdrant collection zaten mevcut değil: {Collection}", collectionName);
            }
        }
    }
}
