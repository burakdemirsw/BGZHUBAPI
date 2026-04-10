using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.QdrantCollection;
using Application.Repositories;
using Application.Services.Settings;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace Persistance.Concretes.Services.Settings
{
    /// <summary>
    /// Qdrant collection yaşam döngüsü yönetim servisi.
    /// Her şirket için ayrı collection oluşturur/siler.
    /// Şirket verilerini temizlemek için ilgili collection silinir.
    /// </summary>
    public sealed class QdrantCollectionService : IQdrantCollectionService
    {
        private readonly IQdrantCollectionRepository _collectionRepo;
        private readonly IQdrantSettingRepository _settingRepo;
        private readonly ILogger<QdrantCollectionService> _logger;

        public QdrantCollectionService(
            IQdrantCollectionRepository collectionRepo,
            IQdrantSettingRepository settingRepo,
            ILogger<QdrantCollectionService> logger)
        {
            _collectionRepo = collectionRepo;
            _settingRepo = settingRepo;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<QdrantCollectionResponse> GetOrCreateCollectionAsync(
            Guid companyId,
            string collectionType,
            int embeddingDimension = 512,
            CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(collectionType);
            ct.ThrowIfCancellationRequested();

            // DB'de var mı kontrol et
            var existing = await _collectionRepo
                .GetWhere(c => c.CompanyId == companyId
                            && c.CollectionType == collectionType
                            && !c.IsBlocked, tracking: false)
                .FirstOrDefaultAsync(ct);

            if (existing is not null)
            {
                return MapToResponse(existing);
            }

            // Yeni collection adı oluştur
            var collectionName = BuildCollectionName(companyId, collectionType);

            // Qdrant'ta collection oluştur
            var client = await CreateQdrantClientAsync(ct);

            var collections = await client.ListCollectionsAsync(ct);
            if (!collections.Any(c => c == collectionName))
            {
                await client.CreateCollectionAsync(
                    collectionName: collectionName,
                    vectorsConfig: new VectorParams
                    {
                        Size = (ulong)embeddingDimension,
                        Distance = Distance.Cosine
                    },
                    cancellationToken: ct);

                // product_id payload index oluştur
                await client.CreatePayloadIndexAsync(
                    collectionName: collectionName,
                    fieldName: "product_id",
                    schemaType: PayloadSchemaType.Keyword,
                    cancellationToken: ct);

                // company_id payload index oluştur
                await client.CreatePayloadIndexAsync(
                    collectionName: collectionName,
                    fieldName: "company_id",
                    schemaType: PayloadSchemaType.Keyword,
                    cancellationToken: ct);

                _logger.LogInformation(
                    "Qdrant collection oluşturuldu: {CollectionName}, CompanyId: {CompanyId}, Type: {Type}, Dimension: {Dim}",
                    collectionName, companyId, collectionType, embeddingDimension);
            }

            // DB'ye kaydet
            var now = DateTime.UtcNow;
            var entity = new QdrantCollection
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                CollectionName = collectionName,
                CollectionType = collectionType,
                EmbeddingDimension = embeddingDimension,
                PointCount = 0,
                IsActive = true,
                IsBlocked = false,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _collectionRepo.AddAsync(entity);
            await _collectionRepo.SaveChangesAsync();

            return MapToResponse(entity);
        }

        /// <inheritdoc />
        public async Task<string?> GetCollectionNameAsync(
            Guid companyId,
            string collectionType,
            CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(collectionType);

            var entity = await _collectionRepo
                .GetWhere(c => c.CompanyId == companyId
                            && c.CollectionType == collectionType
                            && c.IsActive
                            && !c.IsBlocked, tracking: false)
                .FirstOrDefaultAsync(ct);

            return entity?.CollectionName;
        }

        /// <inheritdoc />
        public async Task<List<QdrantCollectionResponse>> GetByCompanyAsync(
            Guid companyId,
            CancellationToken ct = default)
        {
            var entities = await _collectionRepo
                .GetWhere(c => c.CompanyId == companyId, tracking: false)
                .ToListAsync(ct);

            return entities.Select(MapToResponse).ToList();
        }

        /// <inheritdoc />
        public async Task DeleteCollectionAsync(
            Guid companyId,
            string collectionType,
            CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(collectionType);
            ct.ThrowIfCancellationRequested();

            var entity = await _collectionRepo
                .GetWhere(c => c.CompanyId == companyId && c.CollectionType == collectionType)
                .FirstOrDefaultAsync(ct);

            if (entity is null)
            {
                _logger.LogWarning(
                    "Silinecek collection bulunamadı. CompanyId: {CompanyId}, Type: {Type}",
                    companyId, collectionType);
                return;
            }

            // Qdrant'tan sil
            await DeleteQdrantCollectionAsync(entity.CollectionName, ct);

            // DB'den sil
            _collectionRepo.Remove(entity);
            await _collectionRepo.SaveChangesAsync();

            _logger.LogInformation(
                "Collection silindi. CompanyId: {CompanyId}, Type: {Type}, Name: {Name}",
                companyId, collectionType, entity.CollectionName);
        }

        /// <inheritdoc />
        public async Task DeleteAllCollectionsAsync(
            Guid companyId,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            var entities = await _collectionRepo
                .GetWhere(c => c.CompanyId == companyId)
                .ToListAsync(ct);

            if (entities.Count == 0)
            {
                _logger.LogInformation("Silinecek collection yok. CompanyId: {CompanyId}", companyId);
                return;
            }

            // Qdrant'tan hepsini sil
            foreach (var entity in entities)
            {
                ct.ThrowIfCancellationRequested();
                await DeleteQdrantCollectionAsync(entity.CollectionName, ct);
            }

            // DB'den toplu sil
            _collectionRepo.RemoveRange(entities);
            await _collectionRepo.SaveChangesAsync();

            _logger.LogInformation(
                "Şirkete ait {Count} collection silindi. CompanyId: {CompanyId}",
                entities.Count, companyId);
        }

        /// <inheritdoc />
        public async Task UpdatePointCountAsync(
            Guid companyId,
            string collectionType,
            long pointCount,
            CancellationToken ct = default)
        {
            var entity = await _collectionRepo
                .GetWhere(c => c.CompanyId == companyId && c.CollectionType == collectionType)
                .FirstOrDefaultAsync(ct);

            if (entity is null) return;

            entity.PointCount = pointCount;
            entity.UpdatedDate = DateTime.UtcNow;
            _collectionRepo.Update(entity);
            await _collectionRepo.SaveChangesAsync();
        }

        private async Task<QdrantClient> CreateQdrantClientAsync(CancellationToken ct)
        {
            var setting = await _settingRepo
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

        private async Task DeleteQdrantCollectionAsync(string collectionName, CancellationToken ct)
        {
            var client = await CreateQdrantClientAsync(ct);
            var collections = await client.ListCollectionsAsync(ct);

            if (collections.Any(c => c == collectionName))
            {
                await client.DeleteCollectionAsync(collectionName, cancellationToken: ct);
                _logger.LogInformation("Qdrant collection silindi: {CollectionName}", collectionName);
            }
        }

        /// <summary>
        /// Collection adı formatı: {collectionType}_{companyId}
        /// Ör: products_3fa85f64-5717-4562-b3fc-2c963f66afa6
        /// </summary>
        private static string BuildCollectionName(Guid companyId, string collectionType)
            => $"{collectionType.ToLowerInvariant()}_{companyId:N}";

        private static QdrantCollectionResponse MapToResponse(QdrantCollection entity)
            => new(
                Id: entity.Id,
                CompanyId: entity.CompanyId,
                CollectionName: entity.CollectionName,
                CollectionType: entity.CollectionType,
                EmbeddingDimension: entity.EmbeddingDimension,
                PointCount: entity.PointCount,
                IsActive: entity.IsActive,
                IsBlocked: entity.IsBlocked,
                CreatedDate: entity.CreatedDate,
                UpdatedDate: entity.UpdatedDate);
    }
}
