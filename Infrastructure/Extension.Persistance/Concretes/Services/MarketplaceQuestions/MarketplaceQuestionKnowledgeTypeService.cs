using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.RoleUser;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Bilgi kaynağı tipleri (dbo.MarketplaceQuestionKnowledgeTypes): tüm şirketler için ortak; değişiklik yalnız Sistem
/// Yöneticisi. Sistem tipleri (Bilgi, AI Talimatı) migration ile gelir; servis onları varsayılan tip olarak kullanır.
/// </summary>
public sealed class MarketplaceQuestionKnowledgeTypeService(
    IMarketplaceQuestionKnowledgeTypeRepository typeRepository,
    IMarketplaceQuestionKnowledgeSourceRepository knowledgeRepository,
    IRoleUserService roleUserService) : IMarketplaceQuestionKnowledgeTypeService
{
    private const int NameMaxLength = 100;
    private const int DescriptionMaxLength = 500;
    private const int MaxSortOrder = 99999;
    private const int SortOrderStep = 10;

    /// <inheritdoc />
    public async Task<List<MarketplaceQuestionKnowledgeTypeResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var types = await typeRepository
            .GetAll(tracking: false)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.Name)
            .ToListAsync(cancellationToken);

        // Kayıt sayısı tüm şirketleri kapsar; yalnız Sistem Yöneticisi görür.
        var counts = await IsSystemAdminAsync(userId, cancellationToken)
            ? await CountRecordsAsync(cancellationToken)
            : null;
        return types.Select(t => ToResponse(t, counts is null ? null : counts.GetValueOrDefault(t.Id))).ToList();
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionKnowledgeTypeResponse> CreateAsync(Guid userId, CreateMarketplaceQuestionKnowledgeTypeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await EnsureSystemAdminAsync(userId, cancellationToken);
        var (name, usage, description) = Validate(request.Name, request.Usage, request.Description, request.SortOrder);
        await EnsureUniqueNameAsync(name, null, cancellationToken);

        var maxOrder = await typeRepository.GetAll(tracking: false).MaxAsync(t => (int?)t.SortOrder, cancellationToken);
        var now = DateTime.UtcNow;
        var entity = new MarketplaceQuestionKnowledgeType
        {
            Id = Guid.NewGuid(),
            Name = name,
            Usage = usage,
            Description = description,
            SortOrder = request.SortOrder ?? (maxOrder ?? 0) + SortOrderStep,
            IsActive = request.IsActive,
            IsSystem = false,
            CreatedDate = now,
            UpdatedDate = now
        };
        await typeRepository.AddAsync(entity);
        await typeRepository.SaveChangesAsync();
        return ToResponse(entity, 0);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionKnowledgeTypeResponse> UpdateAsync(Guid userId, UpdateMarketplaceQuestionKnowledgeTypeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await EnsureSystemAdminAsync(userId, cancellationToken);
        var entity = await GetAsync(request.Id, cancellationToken);
        var (name, usage, description) = Validate(request.Name, request.Usage, request.Description, request.SortOrder);
        await EnsureUniqueNameAsync(name, entity.Id, cancellationToken);

        var recordCount = await knowledgeRepository.GetWhere(k => k.TypeId == entity.Id, tracking: false).CountAsync(cancellationToken);
        if (usage != entity.Usage)
        {
            // Kullanım değişirse şirketlerin kayıtları bilgiden talimata (ya da tersine) geçerdi.
            if (entity.IsSystem)
                throw AppErrors.MarketplaceQuestionInvalidRequest("Sistem tipinin kullanımı değiştirilemez.");
            if (recordCount > 0)
                throw AppErrors.MarketplaceQuestionInvalidRequest($"Bu tipte {recordCount} kayıt var; kullanımı değiştirilemez.");
        }
        if (entity.IsSystem && !request.IsActive)
            throw AppErrors.MarketplaceQuestionInvalidRequest("Sistem tipi pasif yapılamaz.");

        entity.Name = name;
        entity.Usage = usage;
        entity.Description = description;
        entity.SortOrder = request.SortOrder ?? entity.SortOrder;
        entity.IsActive = request.IsActive;
        entity.UpdatedDate = DateTime.UtcNow;
        await typeRepository.SaveChangesAsync();
        return ToResponse(entity, recordCount);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, MarketplaceQuestionKnowledgeTypeIdRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await EnsureSystemAdminAsync(userId, cancellationToken);
        var entity = await GetAsync(request.Id, cancellationToken);
        if (entity.IsSystem)
            throw AppErrors.MarketplaceQuestionInvalidRequest("Sistem tipi silinemez.");

        var recordCount = await knowledgeRepository.GetWhere(k => k.TypeId == entity.Id, tracking: false).CountAsync(cancellationToken);
        if (recordCount > 0)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Bu tipte {recordCount} kayıt var; silmek yerine pasif yapın.");

        typeRepository.Remove(entity);
        await typeRepository.SaveChangesAsync();
    }

    private async Task<Dictionary<Guid, int>> CountRecordsAsync(CancellationToken cancellationToken) =>
        await knowledgeRepository
            .GetAll(tracking: false)
            .GroupBy(k => k.TypeId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    private static (string Name, string Usage, string? Description) Validate(string? name, string? usage, string? description, int? sortOrder)
    {
        var n = name?.Trim();
        var u = usage?.Trim().ToLowerInvariant();
        var d = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        if (string.IsNullOrEmpty(n) || n.Length > NameMaxLength)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Ad zorunludur ve en fazla {NameMaxLength} karakter olabilir.");
        if (u is null || !MarketplaceQuestionKnowledgeUsages.All.Contains(u))
            throw AppErrors.MarketplaceQuestionInvalidRequest("Geçerli bir kullanım seçin (bilgi ya da talimat).");
        if (d?.Length > DescriptionMaxLength)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Açıklama en fazla {DescriptionMaxLength} karakter olabilir.");
        if (sortOrder is < 0 or > MaxSortOrder)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Sıra 0 ile {MaxSortOrder} arasında olmalıdır.");

        return (n, u, d);
    }

    private async Task EnsureUniqueNameAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        var exists = await typeRepository
            .GetWhere(t => t.Name == name && (exceptId == null || t.Id != exceptId), tracking: false)
            .AnyAsync(cancellationToken);
        if (exists)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"'{name}' adında bir tip zaten var.");
    }

    private async Task<MarketplaceQuestionKnowledgeType> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await typeRepository.GetWhere(t => t.Id == id).FirstOrDefaultAsync(cancellationToken)
        ?? throw AppErrors.MarketplaceQuestionInvalidRequest("Bilgi kaynağı tipi bulunamadı.");

    private Task<bool> IsSystemAdminAsync(Guid userId, CancellationToken cancellationToken) =>
        roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);

    private async Task EnsureSystemAdminAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!await IsSystemAdminAsync(userId, cancellationToken))
            throw AppErrors.SystemAdminRequired;
    }

    private static MarketplaceQuestionKnowledgeTypeResponse ToResponse(MarketplaceQuestionKnowledgeType t, int? recordCount) =>
        new(t.Id, t.Name, t.Usage, t.Description, t.SortOrder, t.IsActive, t.IsSystem, recordCount, t.CreatedDate, t.UpdatedDate);
}
