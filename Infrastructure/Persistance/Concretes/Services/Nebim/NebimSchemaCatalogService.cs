using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Nebim;
using Application.Repositories;
using Application.Services.Nebim;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Nebim;

/// <summary>
/// Nebim şema kataloğu yönetim servisi.
/// </summary>
public sealed class NebimSchemaCatalogService : INebimSchemaCatalogService
{
    private readonly INebimSchemaObjectRepository _schemaObjectRepository;
    private readonly INebimSchemaCategoryRepository _schemaCategoryRepository;
    private readonly INebimSchemaCategoryMapRepository _schemaCategoryMapRepository;
    private readonly INebimSchemaColumnRepository _schemaColumnRepository;
    private readonly INebimSchemaRelationRepository _schemaRelationRepository;

    public NebimSchemaCatalogService(
        INebimSchemaObjectRepository schemaObjectRepository,
        INebimSchemaCategoryRepository schemaCategoryRepository,
        INebimSchemaCategoryMapRepository schemaCategoryMapRepository,
        INebimSchemaColumnRepository schemaColumnRepository,
        INebimSchemaRelationRepository schemaRelationRepository)
    {
        ArgumentNullException.ThrowIfNull(schemaObjectRepository);
        ArgumentNullException.ThrowIfNull(schemaCategoryRepository);
        ArgumentNullException.ThrowIfNull(schemaCategoryMapRepository);
        ArgumentNullException.ThrowIfNull(schemaColumnRepository);
        ArgumentNullException.ThrowIfNull(schemaRelationRepository);

        _schemaObjectRepository = schemaObjectRepository;
        _schemaCategoryRepository = schemaCategoryRepository;
        _schemaCategoryMapRepository = schemaCategoryMapRepository;
        _schemaColumnRepository = schemaColumnRepository;
        _schemaRelationRepository = schemaRelationRepository;
    }

    public async Task<PagedResult<NebimSchemaObjectResponse>> GetObjectsPagedAsync(
        PaginationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var query = _schemaObjectRepository.GetAll(tracking: false);

        if (request.CompanyId != Guid.Empty)
            query = query.Where(x => x.CompanyId == request.CompanyId);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var search = request.SearchTerm.ToLowerInvariant();
            query = query.Where(x =>
                x.ObjectName.ToLower().Contains(search) ||
                (x.BusinessName ?? string.Empty).ToLower().Contains(search) ||
                (x.Domain ?? string.Empty).ToLower().Contains(search));
        }

        var totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        var items = await query
            .OrderBy(x => x.Priority)
            .ThenBy(x => x.ObjectName)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new NebimSchemaObjectResponse(
                x.Id,
                x.CompanyId,
                x.SchemaName,
                x.ObjectName,
                x.ObjectType,
                x.ProcedureCount,
                x.Domain,
                x.BusinessName,
                x.Description,
                x.Priority,
                x.IsAllowed,
                x.LastSyncedAt,
                x.Columns.Count))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return PagedResult<NebimSchemaObjectResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
    }

    public async Task<NebimSchemaObjectResponse> GetObjectByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var schemaObject = await _schemaObjectRepository
            .GetWhere(x => x.Id == id, tracking: false)
            .Select(x => new NebimSchemaObjectResponse(
                x.Id,
                x.CompanyId,
                x.SchemaName,
                x.ObjectName,
                x.ObjectType,
                x.ProcedureCount,
                x.Domain,
                x.BusinessName,
                x.Description,
                x.Priority,
                x.IsAllowed,
                x.LastSyncedAt,
                x.Columns.Count))
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return schemaObject ?? throw new KeyNotFoundException($"Nebim şema objesi bulunamadı. Id={id}");
    }

    public async Task UpdateObjectAsync(
        Guid id,
        UpdateNebimSchemaObjectRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var schemaObject = await _schemaObjectRepository
            .GetWhere(x => x.Id == id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Nebim şema objesi bulunamadı. Id={id}");

        schemaObject.Domain = request.Domain;
        schemaObject.BusinessName = request.BusinessName;
        schemaObject.Description = request.Description;
        schemaObject.Priority = request.Priority;
        schemaObject.IsAllowed = request.IsAllowed;
        schemaObject.UpdatedDate = DateTime.UtcNow;

        await _schemaObjectRepository.SaveChangesAsync().ConfigureAwait(false);
    }

    public async Task<int> UpdateObjectsAllowedAsync(
        UpdateNebimSchemaObjectsAllowedRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Ids is not { Count: > 0 })
            return 0;

        var ids = request.Ids;

        var objects = await _schemaObjectRepository
            .GetWhere(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (objects.Count == 0)
            return 0;

        var now = DateTime.UtcNow;
        foreach (var schemaObject in objects)
        {
            schemaObject.IsAllowed = request.IsAllowed;
            schemaObject.UpdatedDate = now;
        }

        await _schemaObjectRepository.SaveChangesAsync().ConfigureAwait(false);

        return objects.Count;
    }

    public async Task DeleteObjectAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var schemaObject = await _schemaObjectRepository
            .GetWhere(x => x.Id == id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Nebim şema objesi bulunamadı. Id={id}");

        _schemaObjectRepository.Remove(schemaObject);
        await _schemaObjectRepository.SaveChangesAsync().ConfigureAwait(false);
    }

    public async Task<List<NebimSchemaCategoryResponse>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var categories = await _schemaCategoryRepository
            .GetAll(tracking: false)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return categories.Select(MapCategory).ToList();
    }

    public async Task<NebimSchemaCategoryResponse> GetCategoryByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _schemaCategoryRepository
            .GetWhere(x => x.Id == id, tracking: false)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Nebim şema kategorisi bulunamadı. Id={id}");

        return MapCategory(category);
    }

    public async Task<NebimSchemaCategoryResponse> CreateCategoryAsync(
        CreateNebimSchemaCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Kategori adı zorunludur.", nameof(request));

        var normalizedName = request.Name.Trim();
        var hasDuplicate = await _schemaCategoryRepository
            .GetWhere(x => x.Name.ToLower() == normalizedName.ToLower(), tracking: false)
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);

        if (hasDuplicate)
            throw new InvalidOperationException($"Nebim şema kategorisi zaten var: {normalizedName}");

        var now = DateTime.UtcNow;
        var category = new NebimSchemaCategory
        {
            Id = Guid.NewGuid(),
            Name = normalizedName,
            Description = NormalizeOptionalText(request.Description),
            Keywords = NormalizeOptionalText(request.Keywords),
            IsActive = request.IsActive,
            CreatedDate = now,
            UpdatedDate = now
        };

        await _schemaCategoryRepository.AddAsync(category).ConfigureAwait(false);
        await _schemaCategoryRepository.SaveChangesAsync().ConfigureAwait(false);

        return MapCategory(category);
    }

    public async Task UpdateCategoryAsync(
        Guid id,
        UpdateNebimSchemaCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Kategori adı zorunludur.", nameof(request));

        var category = await _schemaCategoryRepository
            .GetWhere(x => x.Id == id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Nebim şema kategorisi bulunamadı. Id={id}");

        var normalizedName = request.Name.Trim();
        var hasDuplicate = await _schemaCategoryRepository
            .GetWhere(x => x.Id != id && x.Name.ToLower() == normalizedName.ToLower(), tracking: false)
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);

        if (hasDuplicate)
            throw new InvalidOperationException($"Nebim şema kategorisi zaten var: {normalizedName}");

        category.Name = normalizedName;
        category.Description = NormalizeOptionalText(request.Description);
        category.Keywords = NormalizeOptionalText(request.Keywords);
        category.IsActive = request.IsActive;
        category.UpdatedDate = DateTime.UtcNow;

        _schemaCategoryRepository.Update(category);
        await _schemaCategoryRepository.SaveChangesAsync().ConfigureAwait(false);
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _schemaCategoryRepository
            .GetWhere(x => x.Id == id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Nebim şema kategorisi bulunamadı. Id={id}");

        _schemaCategoryRepository.Remove(category);
        await _schemaCategoryRepository.SaveChangesAsync().ConfigureAwait(false);
    }

    public async Task<List<NebimSchemaCategoryResponse>> GetObjectCategoriesAsync(Guid schemaObjectId, CancellationToken cancellationToken = default)
    {
        var schemaObjectExists = await _schemaObjectRepository
            .GetWhere(x => x.Id == schemaObjectId, tracking: false)
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!schemaObjectExists)
            throw new KeyNotFoundException($"Nebim şema objesi bulunamadı. Id={schemaObjectId}");

        var categories = await _schemaCategoryMapRepository
            .GetWhere(x => x.NebimSchemaObjectId == schemaObjectId, tracking: false)
            .Select(x => x.NebimSchemaCategory)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return categories.Select(MapCategory).ToList();
    }

    public async Task<int> SetObjectCategoriesAsync(
        Guid schemaObjectId,
        SetNebimSchemaObjectCategoriesRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var schemaObjectExists = await _schemaObjectRepository
            .GetWhere(x => x.Id == schemaObjectId, tracking: false)
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!schemaObjectExists)
            throw new KeyNotFoundException($"Nebim şema objesi bulunamadı. Id={schemaObjectId}");

        var normalizedCategoryIds = (request.CategoryIds ?? [])
            .Where(x => x != Guid.Empty)
            .Distinct()
            .ToList();

        var validCategoryIds = await _schemaCategoryRepository
            .GetWhere(x => normalizedCategoryIds.Contains(x.Id), tracking: false)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (validCategoryIds.Count != normalizedCategoryIds.Count)
            throw new InvalidOperationException("Bazı kategori Id değerleri geçerli değil.");

        var existingMaps = await _schemaCategoryMapRepository
            .GetWhere(x => x.NebimSchemaObjectId == schemaObjectId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var now = DateTime.UtcNow;
        var targetIds = validCategoryIds.ToHashSet();
        var existingIds = existingMaps.Select(x => x.NebimSchemaCategoryId).ToHashSet();

        foreach (var map in existingMaps.Where(x => !targetIds.Contains(x.NebimSchemaCategoryId)))
            _schemaCategoryMapRepository.Remove(map);

        var newMaps = targetIds
            .Where(x => !existingIds.Contains(x))
            .Select(categoryId => new NebimSchemaCategoryMap
            {
                Id = Guid.NewGuid(),
                NebimSchemaObjectId = schemaObjectId,
                NebimSchemaCategoryId = categoryId,
                CreatedDate = now,
                UpdatedDate = now
            })
            .ToList();

        if (newMaps.Count > 0)
            await _schemaCategoryMapRepository.AddRangeAsync(newMaps).ConfigureAwait(false);

        await _schemaCategoryMapRepository.SaveChangesAsync().ConfigureAwait(false);
        return targetIds.Count;
    }

    public async Task<List<NebimSchemaColumnResponse>> GetColumnsByObjectIdAsync(
        Guid schemaObjectId,
        CancellationToken cancellationToken = default)
    {
        return await _schemaColumnRepository
            .GetWhere(x => x.SchemaObjectId == schemaObjectId, tracking: false)
            .OrderBy(x => x.ColumnOrder)
            .Select(ColumnSelector)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<PagedResult<NebimSchemaColumnResponse>> GetColumnsPagedAsync(
        PaginationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var query = _schemaColumnRepository.GetAll(tracking: false);

        if (request.CompanyId != Guid.Empty)
            query = query.Where(x => x.CompanyId == request.CompanyId);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var search = request.SearchTerm.ToLowerInvariant();
            query = query.Where(x =>
                x.ColumnName.ToLower().Contains(search) ||
                (x.BusinessName ?? string.Empty).ToLower().Contains(search));
        }

        var totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        var items = await query
            .OrderBy(x => x.SchemaObjectId)
            .ThenBy(x => x.ColumnOrder)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(ColumnSelector)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return PagedResult<NebimSchemaColumnResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
    }

    public async Task<NebimSchemaColumnResponse> GetColumnByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var column = await _schemaColumnRepository
            .GetWhere(x => x.Id == id, tracking: false)
            .Select(ColumnSelector)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return column ?? throw new KeyNotFoundException($"Nebim şema kolonu bulunamadı. Id={id}");
    }

    public async Task UpdateColumnAsync(
        Guid id,
        UpdateNebimSchemaColumnRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.CoreOrder < 0)
            throw new InvalidOperationException("CoreOrder negatif olamaz.");

        var column = await _schemaColumnRepository
            .GetWhere(x => x.Id == id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Nebim şema kolonu bulunamadı. Id={id}");

        column.BusinessName = request.BusinessName;
        column.Description = request.Description;
        column.IsFilterable = request.IsFilterable;
        column.IsSortable = request.IsSortable;
        column.IsGroupable = request.IsGroupable;
        column.IsMetricSource = request.IsMetricSource;
        column.IsDateField = request.IsDateField;
        column.IsAllowed = request.IsAllowed;
        column.IsCoreColumn = request.IsCoreColumn;
        // CoreOrder yalnizca cekirdek kolonlar icin anlamlidir; 0 = cekirdek degil.
        column.CoreOrder = request.IsCoreColumn ? request.CoreOrder : 0;
        column.UpdatedDate = DateTime.UtcNow;

        await _schemaColumnRepository.SaveChangesAsync().ConfigureAwait(false);
    }

    public async Task<int> UpdateColumnsAllowedAsync(
        UpdateNebimSchemaColumnsAllowedRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Ids is not { Count: > 0 })
            return 0;

        var ids = request.Ids;

        var columns = await _schemaColumnRepository
            .GetWhere(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (columns.Count == 0)
            return 0;

        var now = DateTime.UtcNow;
        foreach (var column in columns)
        {
            column.IsAllowed = request.IsAllowed;
            column.UpdatedDate = now;
        }

        await _schemaColumnRepository.SaveChangesAsync().ConfigureAwait(false);

        return columns.Count;
    }

    public async Task DeleteColumnAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var column = await _schemaColumnRepository
            .GetWhere(x => x.Id == id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Nebim şema kolonu bulunamadı. Id={id}");

        _schemaColumnRepository.Remove(column);
        await _schemaColumnRepository.SaveChangesAsync().ConfigureAwait(false);
    }

    public async Task<List<NebimSchemaRelationResponse>> GetRelationsByObjectIdAsync(
        Guid sourceObjectId,
        CancellationToken cancellationToken = default)
    {
        return await _schemaRelationRepository
            .GetWhere(x => x.SourceObjectId == sourceObjectId, tracking: false)
            .OrderBy(x => x.TargetObjectName)
            .Select(x => new NebimSchemaRelationResponse(
                x.Id,
                x.CompanyId,
                x.SourceObjectId,
                x.SourceObjectName,
                x.SourceColumnName,
                x.TargetSchemaName,
                x.TargetObjectName,
                x.TargetColumnName,
                x.ConstraintName,
                x.IsAllowed,
                x.LastSyncedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task UpdateRelationAsync(
        Guid id,
        UpdateNebimSchemaRelationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var relation = await _schemaRelationRepository
            .GetWhere(x => x.Id == id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Nebim şema ilişkisi bulunamadı. Id={id}");

        relation.IsAllowed = request.IsAllowed;
        relation.UpdatedDate = DateTime.UtcNow;

        await _schemaRelationRepository.SaveChangesAsync().ConfigureAwait(false);
    }

    private static NebimSchemaCategoryResponse MapCategory(NebimSchemaCategory category)
        => new(
            category.Id,
            category.Name,
            category.Description,
            category.Keywords,
            category.IsActive);

    private static string? NormalizeOptionalText(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Kolon projeksiyonu. EF tarafindan SQL'e cevrilebilmesi icin expression olarak tutulur.
    /// </summary>
    private static readonly Expression<Func<NebimSchemaColumn, NebimSchemaColumnResponse>> ColumnSelector =
        x => new NebimSchemaColumnResponse(
            x.Id,
            x.CompanyId,
            x.SchemaObjectId,
            x.SchemaObject != null ? x.SchemaObject.ObjectName : string.Empty,
            x.ColumnName,
            x.DataType,
            x.MaxLength,
            x.Precision,
            x.Scale,
            x.IsNullable,
            x.ColumnOrder,
            x.BusinessName,
            x.Description,
            x.IsFilterable,
            x.IsSortable,
            x.IsGroupable,
            x.IsMetricSource,
            x.IsDateField,
            x.IsAllowed,
            x.IsCoreColumn,
            x.CoreOrder,
            x.LastSyncedAt);
}
