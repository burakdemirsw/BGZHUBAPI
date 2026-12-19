using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// Ortak bilgi bankası (dbo.KnowledgeBaseEntries + dbo.KnowledgeBaseTypes). Ekrandan yapılan işlemler istek yapan
    /// kullanıcının şirketi ve genel kayıtlarla sınırlıdır; başka şirketin kaydı bulunamadı sayılır. Genel kayıtları
    /// (CompanyId boş) ve talimat kullanımlı tipteki kayıtları yalnız Sistem Yöneticisi ekler, değiştirir, siler. Politika
    /// kullanımlı tipteki kayıt (platform politikası) hep geneldir; şirket kullanıcısı onu salt okunur görür.
    /// Kayıt değişince bu sunucudaki AI önbelleği <see cref="IKnowledgeBaseCacheSignal"/> ile geçersiz olur.
    /// </summary>
    public sealed class KnowledgeBaseService(
        IKnowledgeBaseEntryRepository entryRepository,
        IKnowledgeBaseTypeRepository typeRepository,
        IExtensionDefinitionRepository extensionDefinitionRepository,
        IUserRepository userRepository,
        IRoleUserService roleUserService,
        IKnowledgeBaseCacheSignal cacheSignal,
        IKnowledgeBaseCopyService copyService,
        IEnumerable<IKnowledgeBaseCapacityCalculator> capacityCalculators) : IKnowledgeBaseService
    {
        private const int TitleMaxLength = 200;
        private const int ContentMaxLength = KnowledgeBaseApps.ContentMaxLength;
        // Yeni kayıt en sona eklenir; 10'ar arayla sıralanır (araya kayıt eklenebilsin).
        private const int SortOrderStep = 10;
        private const int MaxSortOrder = 99999;

        /// <summary>Uygulamanın talimatlarına seçilebilecek koşullar; listede olmayan uygulamada koşul yoktur.</summary>
        private static readonly IReadOnlyDictionary<string, KnowledgeBaseConditionResponse[]> AppConditions =
            new Dictionary<string, KnowledgeBaseConditionResponse[]>(StringComparer.Ordinal)
            {
                [KnowledgeBaseApps.AiChat] = [new(KnowledgeBaseConditions.NoToolMatch, "Soruya uygun araç bulunamazsa")],
            };

        /// <summary>Uygulamanın kayıtlarının bağlanabileceği eklentiler; listede olmayan uygulamada kayıt eklentiye bağlanmaz.</summary>
        private static readonly IReadOnlyDictionary<string, Expression<Func<ExtensionDefinition, bool>>> AppExtensionFilters =
            new Dictionary<string, Expression<Func<ExtensionDefinition, bool>>>(StringComparer.Ordinal)
            {
                // Sohbette @etiketle çağrılabilen eklentiler
                [KnowledgeBaseApps.AiChat] = d => d.IsActive && d.Mention != null && d.Mention != "",
            };

        /// <inheritdoc />
        public async Task<KnowledgeBaseMetaResponse> GetMetaAsync(Guid userId, KnowledgeBaseAppRequest request, CancellationToken cancellationToken = default)
        {
            var app = ValidateApp(request?.AppCode);
            await GetCompanyIdAsync(userId, cancellationToken);
            var isSystemAdmin = await IsSystemAdminAsync(userId, cancellationToken);

            // Talimat tipini yalnız Sistem Yöneticisi seçebilir; diğer kullanıcıya yalnız bilgi tipleri gider.
            var types = await typeRepository
                .GetWhere(t => t.IsActive && (t.AppCode == null || t.AppCode == app)
                    && (isSystemAdmin || t.Usage == KnowledgeBaseUsages.Knowledge), tracking: false)
                .OrderBy(t => t.SortOrder)
                .ThenBy(t => t.Name)
                .Select(t => new KnowledgeBaseTypeResponse(t.Id, t.Name, t.Usage, t.Description, t.IsActive))
                .ToListAsync(cancellationToken);

            var conditions = AppConditions.TryGetValue(app, out var list) ? list.ToList() : [];
            var extensions = await GetExtensionOptionsAsync(app, cancellationToken);

            return new KnowledgeBaseMetaResponse(isSystemAdmin, types, conditions, extensions);
        }

        /// <inheritdoc />
        public async Task<List<KnowledgeBaseEntryResponse>> GetEntriesAsync(Guid userId, KnowledgeBaseAppRequest request, CancellationToken cancellationToken = default)
        {
            var app = ValidateApp(request?.AppCode);
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var isSystemAdmin = await IsSystemAdminAsync(userId, cancellationToken);

            var rows = await entryRepository
                .GetWhere(e => e.AppCode == app && e.MemoryScope == null && (e.CompanyId == null || e.CompanyId == companyId), tracking: false)
                .Include(e => e.KnowledgeType)
                // KnowledgeBaseUsages.Order ile aynı sıra (politika, talimat, bilgi); SQL'e çevrilsin diye açık yazılır.
                .OrderBy(e => e.KnowledgeType.Usage == KnowledgeBaseUsages.Policy ? 0
                    : e.KnowledgeType.Usage == KnowledgeBaseUsages.Instruction ? 1 : 2)
                .ThenBy(e => e.CompanyId == null ? 0 : 1)
                .ThenBy(e => e.SortOrder)
                .ThenBy(e => e.Title)
                .ToListAsync(cancellationToken);

            var extensionNames = await GetExtensionNamesAsync(rows.Select(r => r.ExtensionId), cancellationToken);
            return rows
                .Select(e => ToResponse(e, e.KnowledgeType, extensionNames, CanEdit(isSystemAdmin, e.CompanyId is null, e.KnowledgeType.Usage)))
                .ToList();
        }

        /// <inheritdoc />
        public async Task<KnowledgeBaseCapacityResponse?> GetCapacityAsync(Guid userId, KnowledgeBaseAppRequest request, CancellationToken cancellationToken = default)
        {
            var app = ValidateApp(request?.AppCode);
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            if (capacityCalculators.FirstOrDefault(c => c.AppCode == app) is not { } calculator)
                return null;

            return calculator.Calculate(await GetPromptEntriesAsync(companyId, app, null, cancellationToken));
        }

        /// <inheritdoc />
        public async Task<KnowledgeBaseEntryResponse> CreateAsync(Guid userId, CreateKnowledgeBaseEntryRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var app = ValidateApp(request.AppCode);
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var isSystemAdmin = await IsSystemAdminAsync(userId, cancellationToken);

            var type = request.TypeId is { } typeId
                ? await GetSelectableTypeAsync(typeId, app, cancellationToken)
                : await GetSystemTypeAsync(KnowledgeBaseUsages.Knowledge, cancellationToken);
            // Politika bütün şirketlerde geçer: kayıt hep genel olur.
            var isGeneral = request.IsGeneral || type.Usage == KnowledgeBaseUsages.Policy;
            EnsureCanEdit(isSystemAdmin, isGeneral, type.Usage);

            var (title, content) = ValidateText(request.Title, request.Content);
            var condition = ValidateCondition(app, type.Usage, request.Condition);
            var extensionId = await ValidateExtensionAsync(app, request.ExtensionId, cancellationToken);
            ValidateSortOrder(request.SortOrder);

            var ownerCompanyId = isGeneral ? (Guid?)null : companyId;
            var now = DateTime.UtcNow;
            var entity = new KnowledgeBaseEntry
            {
                Id = Guid.NewGuid(),
                AppCode = app,
                CompanyId = ownerCompanyId,
                TypeId = type.Id,
                ExtensionId = extensionId,
                Title = title,
                Content = content,
                Condition = condition,
                SortOrder = request.SortOrder ?? await NextSortOrderAsync(app, ownerCompanyId, type.Usage, cancellationToken),
                IsActive = request.IsActive,
                CreatedDate = now,
                UpdatedDate = now
            };
            await entryRepository.AddAsync(entity);
            // "Diğer uygulamalara da ekle": kopyalar aynı kayıtta yazılır, biri geçersizse hiçbiri yazılmaz.
            await copyService.AddCopiesAsync(userId, entity, type, request.CopyToAppCodes, cancellationToken);
            await entryRepository.SaveChangesAsync();
            cacheSignal.Changed();

            var extensionNames = await GetExtensionNamesAsync([entity.ExtensionId], cancellationToken);
            return ToResponse(entity, type, extensionNames, canEdit: true);
        }

        /// <inheritdoc />
        public async Task<KnowledgeBaseEntryResponse> UpdateAsync(Guid userId, UpdateKnowledgeBaseEntryRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var (entity, isSystemAdmin) = await GetVisibleAsync(userId, request.Id, cancellationToken);
            var isGeneral = entity.CompanyId is null;
            EnsureCanEdit(isSystemAdmin, isGeneral, entity.KnowledgeType.Usage);

            // Tip değişmiyorsa (pasif olsa da) kayıt düzenlenebilir; yeni tip aktif olmalı.
            var type = request.TypeId is { } typeId && typeId != entity.TypeId
                ? await GetSelectableTypeAsync(typeId, entity.AppCode, cancellationToken)
                : entity.KnowledgeType;
            EnsureCanEdit(isSystemAdmin, isGeneral, type.Usage);
            if (!isGeneral && type.Usage == KnowledgeBaseUsages.Policy)
                throw AppErrors.KnowledgeBaseInvalidRequest("Politika bütün şirketlerde geçer; şirkete özel kayıt politikaya çevrilemez.");

            var (title, content) = ValidateText(request.Title, request.Content);
            var condition = ValidateCondition(entity.AppCode, type.Usage, request.Condition);
            // Sonradan pasife alınan eklentiye bağlı kayıt, eklentisi değişmedikçe düzenlenebilir.
            var extensionId = request.ExtensionId == entity.ExtensionId
                ? entity.ExtensionId
                : await ValidateExtensionAsync(entity.AppCode, request.ExtensionId, cancellationToken);
            ValidateSortOrder(request.SortOrder);

            entity.TypeId = type.Id;
            entity.KnowledgeType = type;
            entity.ExtensionId = extensionId;
            entity.Title = title;
            entity.Content = content;
            entity.Condition = condition;
            entity.SortOrder = request.SortOrder ?? entity.SortOrder;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.UtcNow;
            await entryRepository.SaveChangesAsync();
            cacheSignal.Changed();

            var extensionNames = await GetExtensionNamesAsync([entity.ExtensionId], cancellationToken);
            return ToResponse(entity, type, extensionNames, canEdit: true);
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid userId, KnowledgeBaseEntryIdRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            var (entity, isSystemAdmin) = await GetVisibleAsync(userId, request.Id, cancellationToken);
            EnsureCanEdit(isSystemAdmin, entity.CompanyId is null, entity.KnowledgeType.Usage);

            entryRepository.Remove(entity);
            await entryRepository.SaveChangesAsync();
            cacheSignal.Changed();
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<KnowledgeBasePromptEntry>> GetPromptEntriesAsync(Guid companyId, string appCode, Guid? extensionId, CancellationToken cancellationToken = default) =>
            await entryRepository
                .GetWhere(e => e.AppCode == appCode && e.IsActive && e.KnowledgeType.IsActive && e.MemoryScope == null
                    && (e.CompanyId == null || e.CompanyId == companyId)
                    && (e.ExtensionId == null || e.ExtensionId == extensionId), tracking: false)
                .OrderBy(e => e.CompanyId == null ? 0 : 1)
                .ThenBy(e => e.SortOrder)
                .ThenBy(e => e.CreatedDate)
                .Select(e => new KnowledgeBasePromptEntry(e.KnowledgeType.Usage, e.Title, e.Content, e.Condition))
                .ToListAsync(cancellationToken);

        // ══════════════════════════════════════════════════════════════════════════════
        // YARDIMCILAR
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Genel kayıt, talimat ve politika yalnız Sistem Yöneticisi'nin; şirket kaydındaki bilgiyi şirket kullanıcısı da
        /// değiştirir.
        /// </summary>
        private static bool CanEdit(bool isSystemAdmin, bool isGeneral, string usage) =>
            isSystemAdmin || (!isGeneral && usage == KnowledgeBaseUsages.Knowledge);

        private static void EnsureCanEdit(bool isSystemAdmin, bool isGeneral, string usage)
        {
            if (!CanEdit(isSystemAdmin, isGeneral, usage))
                throw AppErrors.SystemAdminRequired;
        }

        private static string ValidateApp(string? appCode)
        {
            var code = appCode?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code) || !KnowledgeBaseApps.All.Contains(code))
                throw AppErrors.KnowledgeBaseInvalidRequest("Geçerli bir uygulama seçin.");
            return code;
        }

        private static (string Title, string Content) ValidateText(string? title, string? content)
        {
            var t = title?.Trim();
            var c = content?.Trim();
            if (string.IsNullOrEmpty(t) || t.Length > TitleMaxLength)
                throw AppErrors.KnowledgeBaseInvalidRequest($"Başlık zorunludur ve en fazla {TitleMaxLength} karakter olabilir.");
            if (string.IsNullOrEmpty(c) || c.Length > ContentMaxLength)
                throw AppErrors.KnowledgeBaseInvalidRequest($"Metin zorunludur ve en fazla {ContentMaxLength} karakter olabilir.");
            return (t, c);
        }

        /// <summary>Koşul yalnız talimatta olur ve uygulamanın koşullarından biri olmalıdır; bilgide yok sayılır.</summary>
        private static string? ValidateCondition(string app, string usage, string? condition)
        {
            var code = condition?.Trim();
            if (usage != KnowledgeBaseUsages.Instruction || string.IsNullOrEmpty(code))
                return null;
            if (!AppConditions.TryGetValue(app, out var list) || !list.Any(c => c.Code == code))
                throw AppErrors.KnowledgeBaseInvalidRequest("Geçerli bir koşul seçin.");
            return code;
        }

        private async Task<Guid?> ValidateExtensionAsync(string app, Guid? extensionId, CancellationToken cancellationToken)
        {
            if (extensionId is not { } id || id == Guid.Empty)
                return null;
            if (!AppExtensionFilters.TryGetValue(app, out var filter)
                || !await extensionDefinitionRepository.GetWhere(filter, tracking: false).AnyAsync(d => d.Id == id, cancellationToken))
                throw AppErrors.KnowledgeBaseInvalidRequest("Geçerli bir eklenti seçin.");
            return id;
        }

        private static void ValidateSortOrder(int? sortOrder)
        {
            if (sortOrder is < 0 or > MaxSortOrder)
                throw AppErrors.KnowledgeBaseInvalidRequest($"Sıra 0 ile {MaxSortOrder} arasında olmalıdır.");
        }

        private async Task<List<KnowledgeBaseExtensionResponse>> GetExtensionOptionsAsync(string app, CancellationToken cancellationToken)
        {
            if (!AppExtensionFilters.TryGetValue(app, out var filter))
                return [];
            return await extensionDefinitionRepository
                .GetWhere(filter, tracking: false)
                .OrderBy(d => d.Name)
                .Select(d => new KnowledgeBaseExtensionResponse(d.Id, d.Name))
                .ToListAsync(cancellationToken);
        }

        private async Task<IReadOnlyDictionary<Guid, string>> GetExtensionNamesAsync(IEnumerable<Guid?> extensionIds, CancellationToken cancellationToken)
        {
            var ids = extensionIds.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
            if (ids.Count == 0)
                return new Dictionary<Guid, string>();
            return await extensionDefinitionRepository
                .GetWhere(d => ids.Contains(d.Id), tracking: false)
                .ToDictionaryAsync(d => d.Id, d => d.Name, cancellationToken);
        }

        private async Task<int> NextSortOrderAsync(string app, Guid? companyId, string usage, CancellationToken cancellationToken)
        {
            var max = await entryRepository
                .GetWhere(e => e.AppCode == app && e.CompanyId == companyId && e.KnowledgeType.Usage == usage, tracking: false)
                .MaxAsync(e => (int?)e.SortOrder, cancellationToken);
            return Math.Min((max ?? 0) + SortOrderStep, MaxSortOrder);
        }

        /// <summary>Kayda seçilebilecek tip: var, aktif ve uygulamada geçerli olmalı.</summary>
        private async Task<KnowledgeBaseType> GetSelectableTypeAsync(Guid typeId, string app, CancellationToken cancellationToken) =>
            await typeRepository
                .GetWhere(t => t.Id == typeId && t.IsActive && (t.AppCode == null || t.AppCode == app))
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.KnowledgeBaseInvalidRequest("Geçerli (aktif) bir tip seçin.");

        /// <summary>Kullanımın sistem tipi (Bilgi / Talimat; migration ile gelir).</summary>
        private async Task<KnowledgeBaseType> GetSystemTypeAsync(string usage, CancellationToken cancellationToken) =>
            await typeRepository
                .GetWhere(t => t.IsSystem && t.Usage == usage)
                .OrderBy(t => t.SortOrder)
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.KnowledgeBaseInvalidRequest("Bilgi bankası tipleri tanımlı değil (migration çalıştırılmamış).");

        /// <summary>
        /// Kullanıcının görebildiği kayıt: kendi şirketinin ya da genel kayıt; başkasınınki bulunamadı sayılır. Hafıza kayıtları
        /// bu ekranın değildir (IAiMemoryService).
        /// </summary>
        private async Task<(KnowledgeBaseEntry Entity, bool IsSystemAdmin)> GetVisibleAsync(Guid userId, Guid id, CancellationToken cancellationToken)
        {
            var companyId = await GetCompanyIdAsync(userId, cancellationToken);
            var entity = await entryRepository
                .GetWhere(e => e.Id == id && e.MemoryScope == null && (e.CompanyId == null || e.CompanyId == companyId))
                .Include(e => e.KnowledgeType)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.KnowledgeBaseEntryNotFound;
            return (entity, await IsSystemAdminAsync(userId, cancellationToken));
        }

        private Task<bool> IsSystemAdminAsync(Guid userId, CancellationToken cancellationToken) =>
            roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);

        private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        {
            var companyId = await userRepository
                .GetWhere(u => u.Id == userId, tracking: false)
                .Select(u => u.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);

            return companyId ?? throw AppErrors.KnowledgeBaseAccessDenied;
        }

        private static KnowledgeBaseEntryResponse ToResponse(KnowledgeBaseEntry e, KnowledgeBaseType type, IReadOnlyDictionary<Guid, string> extensionNames, bool canEdit) =>
            new(e.Id, e.AppCode, e.CompanyId is null, type.Id, type.Name, type.Usage,
                e.ExtensionId,
                e.ExtensionId is { } extensionId && extensionNames.TryGetValue(extensionId, out var name) ? name : null,
                e.Title, e.Content, e.Condition, e.SortOrder, e.IsActive, canEdit, e.CreatedDate, e.UpdatedDate);
    }
}
