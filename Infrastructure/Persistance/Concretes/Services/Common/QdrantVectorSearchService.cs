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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Qdrant Cloud ile vektör arama servisi.
    /// </summary>
    public sealed class QdrantVectorSearchService : IVectorSearchService
    {
        private readonly QdrantClient _client;
        private readonly IProductRepository _productRepo;
        private readonly IRepository<ProductEmbedding> _embeddingRepo;
        private readonly ILogger<QdrantVectorSearchService> _logger;
        private readonly string _collectionName;
        private readonly int _embeddingDimension;

        public QdrantVectorSearchService(
            IConfiguration config,
            IProductRepository productRepo,
            IRepository<ProductEmbedding> embeddingRepo,
            ILogger<QdrantVectorSearchService> logger)
        {
            _productRepo = productRepo;
            _embeddingRepo = embeddingRepo;
            _logger = logger;

            _collectionName = config["Qdrant:CollectionName"] ?? "product_embeddings";
            _embeddingDimension = config.GetValue<int>("Qdrant:EmbeddingDimension", 512);

            var host = config["Qdrant:Host"]
                ?? throw new ArgumentException("Qdrant:Host configuration is required");

            var port = config.GetValue<int>("Qdrant:Port", 6334);
            var apiKey = config["Qdrant:ApiKey"];
            var https = config.GetValue<bool>("Qdrant:UseHttps", true);

            _client = new QdrantClient(
                host: host,
                port: port,
                https: https,
                apiKey: apiKey);

            _logger.LogInformation("Qdrant client initialized: {Host}:{Port}, Collection: {Collection}",
                host, port, _collectionName);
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

            var searchResult = await _client.SearchAsync(
                collectionName: _collectionName,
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

            await _client.UpsertAsync(
                collectionName: _collectionName,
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

            await _client.DeleteAsync(
                collectionName: _collectionName,
                filter: filter,
                cancellationToken: ct);

            _logger.LogDebug("Embedding silindi. ProductId: {ProductId}", productId);
        }

        /// <inheritdoc />
        public async Task EnsureCollectionExistsAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var collections = await _client.ListCollectionsAsync(ct);

            if (collections.Any(c => c == _collectionName))
            {
                _logger.LogDebug("Collection zaten mevcut: {Collection}", _collectionName);
                return;
            }

            // Collection oluştur
            await _client.CreateCollectionAsync(
                collectionName: _collectionName,
                vectorsConfig: new VectorParams
                {
                    Size = (ulong)_embeddingDimension,
                    Distance = Distance.Cosine
                },
                cancellationToken: ct);

            // Payload index oluştur (product_id için)
            await _client.CreatePayloadIndexAsync(
                collectionName: _collectionName,
                fieldName: "product_id",
                schemaType: PayloadSchemaType.Keyword,
                cancellationToken: ct);

            _logger.LogInformation("Collection oluşturuldu: {Collection}, Dimension: {Dim}",
                _collectionName, _embeddingDimension);
        }

        /// <inheritdoc />
        public async Task<ulong> GetVectorCountAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var collectionInfo = await _client.GetCollectionInfoAsync(_collectionName, ct);
            return collectionInfo.PointsCount;
        }

        /// <inheritdoc />
        public async Task DeleteCollectionAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var collections = await _client.ListCollectionsAsync(ct);

            if (collections.Any(c => c == _collectionName))
            {
                await _client.DeleteCollectionAsync(_collectionName, cancellationToken: ct);
                _logger.LogInformation("Qdrant collection silindi: {Collection}", _collectionName);
            }
            else
            {
                _logger.LogInformation("Qdrant collection zaten mevcut değil: {Collection}", _collectionName);
            }
        }
    }
}
