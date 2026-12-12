#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// <see cref="IImageVectorStore"/>'un Qdrant uygulaması. Uygulama boyunca tek bağlantı kullanılır (istemci eşzamanlı
    /// kullanıma uygundur); bağlantı ilk kullanımda kurulur.
    /// </summary>
    public sealed class QdrantImageVectorStore(IOptions<QdrantOptions> options) : IImageVectorStore, IDisposable
    {
        private const string ItemIdField = "item_id";

        private readonly QdrantOptions _options = options.Value;
        private readonly Lazy<QdrantClient> _client = new(() => new QdrantClient(
            options.Value.Host!.Trim(),
            options.Value.Port,
            options.Value.UseHttps,
            string.IsNullOrWhiteSpace(options.Value.ApiKey) ? null : options.Value.ApiKey,
            TimeSpan.FromSeconds(Math.Max(options.Value.TimeoutSeconds, 1))));

        private readonly ConcurrentDictionary<string, bool> _ensuredCollections = new(StringComparer.Ordinal);

        /// <inheritdoc />
        public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.Host);

        /// <inheritdoc />
        public async Task EnsureCollectionAsync(string collection, int dimension, CancellationToken cancellationToken = default)
        {
            if (_ensuredCollections.ContainsKey(collection))
                return;

            if (!await _client.Value.CollectionExistsAsync(collection, cancellationToken))
            {
                await _client.Value.CreateCollectionAsync(
                    collection,
                    new VectorParams { Size = (ulong)dimension, Distance = Distance.Cosine },
                    cancellationToken: cancellationToken);
                // Arama sonucu kayıt bazında gruplanır; gruplama alanı indekslenir.
                await _client.Value.CreatePayloadIndexAsync(collection, ItemIdField, PayloadSchemaType.Keyword, cancellationToken: cancellationToken);
            }

            _ensuredCollections.TryAdd(collection, true);
        }

        /// <inheritdoc />
        public Task UpsertAsync(string collection, IReadOnlyList<ImageVectorPoint> points, CancellationToken cancellationToken = default)
            => points.Count == 0
                ? Task.CompletedTask
                : _client.Value.UpsertAsync(
                    collection,
                    points.Select(p => new PointStruct
                    {
                        Id = p.Id,
                        Vectors = p.Vector,
                        Payload = { [ItemIdField] = p.ItemId },
                    }).ToList(),
                    cancellationToken: cancellationToken);

        /// <inheritdoc />
        public async Task DeleteAsync(string collection, IReadOnlyCollection<Guid> pointIds, CancellationToken cancellationToken = default)
        {
            if (pointIds.Count == 0)
                return;

            try
            {
                await _client.Value.DeleteAsync(collection, pointIds.ToList(), cancellationToken: cancellationToken);
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
            {
                // Koleksiyon yoksa silinecek vektör de yoktur.
            }
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<ImageVectorHit>> SearchAsync(string collection, float[] vector, int limit, float minScore, CancellationToken cancellationToken = default)
            => QueryAsync(collection, vector, limit, minScore, cancellationToken);

        /// <inheritdoc />
        public Task<IReadOnlyList<ImageVectorHit>> SearchByPointAsync(string collection, Guid pointId, int limit, float minScore, CancellationToken cancellationToken = default)
            => QueryAsync(collection, pointId, limit, minScore, cancellationToken);

        private async Task<IReadOnlyList<ImageVectorHit>> QueryAsync(string collection, Query query, int limit, float minScore, CancellationToken cancellationToken)
        {
            try
            {
                var groups = await _client.Value.QueryGroupsAsync(
                    collection,
                    ItemIdField,
                    query: query,
                    scoreThreshold: minScore,
                    limit: (ulong)limit,
                    groupSize: 1,
                    cancellationToken: cancellationToken);

                return groups
                    .Where(g => g.Hits.Count > 0)
                    .Select(g => new ImageVectorHit(g.Id.StringValue, g.Hits[0].Score))
                    .OrderByDescending(h => h.Score)
                    .ToList();
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
            {
                return [];
            }
        }

        public void Dispose()
        {
            if (_client.IsValueCreated)
                _client.Value.Dispose();
        }
    }
}
