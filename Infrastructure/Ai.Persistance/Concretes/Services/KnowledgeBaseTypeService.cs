using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Application.DTOs.RoleUser;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// Ortak bilgi bankası tipleri (dbo.KnowledgeBaseTypes). Bütün şirketler için ortaktır; değişiklik yalnız Sistem
    /// Yöneticisi. Uygulamanın tipi (AppCode dolu) yalnız o uygulamada, ortak tip (AppCode boş) bütün uygulamalarda geçer;
    /// ad, tipin geçtiği uygulamalarda benzersizdir. Sistem tipleri (Bilgi, Talimat) migration ile gelir.
    /// </summary>
    public sealed class KnowledgeBaseTypeService(
        IKnowledgeBaseTypeRepository typeRepository,
        IKnowledgeBaseEntryRepository entryRepository,
        IRoleUserService roleUserService,
        IKnowledgeBaseCacheSignal cacheSignal) : IKnowledgeBaseTypeService
    {
        private const int NameMaxLength = 100;
        private const int DescriptionMaxLength = 500;
        private const int MaxSortOrder = 99999;
        private const int SortOrderStep = 10;

        /// <inheritdoc />
        public async Task<List<KnowledgeBaseTypeDetailResponse>> GetTypesAsync(Guid userId, KnowledgeBaseTypeListRequest request, CancellationToken cancellationToken = default)
        {
            var app = string.IsNullOrWhiteSpace(request?.AppCode) ? null : ValidateApp(request.AppCode);
            var types = await typeRepository
                .GetWhere(t => app == null || t.AppCode == null || t.AppCode == app, tracking: false)
                .OrderBy(t => t.SortOrder)
                .ThenBy(t => t.Name)
                .ToListAsync(cancellationToken);

            // Kayıt sayısı bütün şirketleri kapsar; yalnız Sistem Yöneticisi görür.
            Dictionary<Guid, int>? counts = null;
            if (await IsSystemAdminAsync(userId, cancellationToken))
            {
                var ids = types.Select(t => t.Id).ToList();
                counts = await entryRepository
                    .GetWhere(e => ids.Contains(e.TypeId), tracking: false)
                    .GroupBy(e => e.TypeId)
                    .Select(g => new { g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
            }

            return types.Select(t => ToResponse(t, counts?.GetValueOrDefault(t.Id))).ToList();
        }

        /// <inheritdoc />
        public async Task<KnowledgeBaseTypeDetailResponse> CreateAsync(Guid userId, CreateKnowledgeBaseTypeRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureSystemAdminAsync(userId, cancellationToken);
            var typeApp = request.IsShared ? null : ValidateApp(request.AppCode);
            var (name, usage, description) = Validate(request.Name, request.Usage, request.Description, request.SortOrder);
            await EnsureUniqueNameAsync(name, typeApp, null, cancellationToken);

            var maxOrder = await typeRepository
                .GetWhere(t => typeApp == null || t.AppCode == null || t.AppCode == typeApp, tracking: false)
                .MaxAsync(t => (int?)t.SortOrder, cancellationToken);
            var now = DateTime.UtcNow;
            var entity = new KnowledgeBaseType
            {
                Id = Guid.NewGuid(),
                AppCode = typeApp,
                Name = name,
                Usage = usage,
                Description = description,
                SortOrder = request.SortOrder ?? Math.Min((maxOrder ?? 0) + SortOrderStep, MaxSortOrder),
                IsActive = request.IsActive,
                IsSystem = false,
                CreatedDate = now,
                UpdatedDate = now
            };
            await typeRepository.AddAsync(entity);
            await typeRepository.SaveChangesAsync();
            cacheSignal.Changed();
            return ToResponse(entity, 0);
        }

        /// <inheritdoc />
        public async Task<KnowledgeBaseTypeDetailResponse> UpdateAsync(Guid userId, UpdateKnowledgeBaseTypeRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureSystemAdminAsync(userId, cancellationToken);
            var entity = await GetAsync(request.Id, cancellationToken);
            var (name, usage, description) = Validate(request.Name, request.Usage, request.Description, request.SortOrder);
            await EnsureUniqueNameAsync(name, entity.AppCode, entity.Id, cancellationToken);

            var recordCount = await CountRecordsAsync(entity.Id, cancellationToken);
            if (usage != entity.Usage)
            {
                // Kullanım değişirse şirketlerin kayıtları bilgiden talimata (ya da tersine) geçerdi.
                if (entity.IsSystem)
                    throw AppErrors.KnowledgeBaseInvalidRequest("Sistem tipinin kullanımı değiştirilemez.");
                if (recordCount > 0)
                    throw AppErrors.KnowledgeBaseInvalidRequest($"Bu tipte {recordCount} kayıt var; kullanımı değiştirilemez.");
            }
            if (entity.IsSystem && !request.IsActive)
                throw AppErrors.KnowledgeBaseInvalidRequest("Sistem tipi pasif yapılamaz.");

            entity.Name = name;
            entity.Usage = usage;
            entity.Description = description;
            entity.SortOrder = request.SortOrder ?? entity.SortOrder;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.UtcNow;
            await typeRepository.SaveChangesAsync();
            cacheSignal.Changed();
            return ToResponse(entity, recordCount);
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid userId, KnowledgeBaseTypeIdRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureSystemAdminAsync(userId, cancellationToken);
            var entity = await GetAsync(request.Id, cancellationToken);
            if (entity.IsSystem)
                throw AppErrors.KnowledgeBaseInvalidRequest("Sistem tipi silinemez.");

            var recordCount = await CountRecordsAsync(entity.Id, cancellationToken);
            if (recordCount > 0)
                throw AppErrors.KnowledgeBaseInvalidRequest($"Bu tipte {recordCount} kayıt var; silmek yerine pasif yapın.");

            typeRepository.Remove(entity);
            await typeRepository.SaveChangesAsync();
            cacheSignal.Changed();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // YARDIMCILAR
        // ══════════════════════════════════════════════════════════════════════════════

        private static string ValidateApp(string? appCode)
        {
            var code = appCode?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code) || !KnowledgeBaseApps.All.Contains(code))
                throw AppErrors.KnowledgeBaseInvalidRequest("Geçerli bir uygulama seçin.");
            return code;
        }

        private static (string Name, string Usage, string? Description) Validate(string? name, string? usage, string? description, int? sortOrder)
        {
            var n = name?.Trim();
            var u = usage?.Trim().ToLowerInvariant();
            var d = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

            if (string.IsNullOrEmpty(n) || n.Length > NameMaxLength)
                throw AppErrors.KnowledgeBaseInvalidRequest($"Ad zorunludur ve en fazla {NameMaxLength} karakter olabilir.");
            if (u is null || !KnowledgeBaseUsages.All.Contains(u))
                throw AppErrors.KnowledgeBaseInvalidRequest("Geçerli bir kullanım seçin (bilgi, talimat ya da politika).");
            if (d?.Length > DescriptionMaxLength)
                throw AppErrors.KnowledgeBaseInvalidRequest($"Açıklama en fazla {DescriptionMaxLength} karakter olabilir.");
            if (sortOrder is < 0 or > MaxSortOrder)
                throw AppErrors.KnowledgeBaseInvalidRequest($"Sıra 0 ile {MaxSortOrder} arasında olmalıdır.");

            return (n, u, d);
        }

        /// <summary>
        /// Ad, tipin geçtiği uygulamalarda benzersiz olmalı: uygulamanın tipi o uygulamanın ve ortak tiplerin adlarıyla, ortak tip
        /// bütün tiplerin adlarıyla çakışmamalı (büyük / küçük harf veritabanı karşılaştırmasına göre).
        /// </summary>
        private async Task EnsureUniqueNameAsync(string name, string? typeApp, Guid? exceptId, CancellationToken cancellationToken)
        {
            var exists = await typeRepository
                .GetWhere(t => t.Name == name
                    && (exceptId == null || t.Id != exceptId)
                    && (typeApp == null || t.AppCode == null || t.AppCode == typeApp), tracking: false)
                .AnyAsync(cancellationToken);
            if (exists)
                throw AppErrors.KnowledgeBaseInvalidRequest($"'{name}' adında bir tip zaten var.");
        }

        private Task<int> CountRecordsAsync(Guid typeId, CancellationToken cancellationToken) =>
            entryRepository.GetWhere(e => e.TypeId == typeId, tracking: false).CountAsync(cancellationToken);

        private async Task<KnowledgeBaseType> GetAsync(Guid id, CancellationToken cancellationToken) =>
            await typeRepository.GetWhere(t => t.Id == id).FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.KnowledgeBaseTypeNotFound;

        private Task<bool> IsSystemAdminAsync(Guid userId, CancellationToken cancellationToken) =>
            roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);

        private async Task EnsureSystemAdminAsync(Guid userId, CancellationToken cancellationToken)
        {
            if (!await IsSystemAdminAsync(userId, cancellationToken))
                throw AppErrors.SystemAdminRequired;
        }

        private static KnowledgeBaseTypeDetailResponse ToResponse(KnowledgeBaseType t, int? recordCount) =>
            new(t.Id, t.Name, t.Usage, t.Description, t.SortOrder, t.IsActive, t.IsSystem, t.AppCode, t.AppCode is null,
                recordCount, t.CreatedDate, t.UpdatedDate);
    }
}
