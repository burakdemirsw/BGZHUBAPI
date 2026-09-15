using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Nebim;
using Application.Repositories;
using Application.Services.Nebim;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Extension.Erp.Nebim;

/// <summary>
/// Nebim query catalog yönetim servisi.
/// </summary>
public sealed class NebimQueryCatalogService : INebimQueryCatalogService
{
    private readonly INebimQueryRepository _nebimQueryRepository;
    private readonly INebimQueryCategoryRepository _nebimQueryCategoryRepository;
    private readonly INebimQueryCategoryMapRepository _nebimQueryCategoryMapRepository;
    private readonly INebimQueryParameterRepository _nebimQueryParameterRepository;

    public NebimQueryCatalogService(
        INebimQueryRepository nebimQueryRepository,
        INebimQueryCategoryRepository nebimQueryCategoryRepository,
        INebimQueryCategoryMapRepository nebimQueryCategoryMapRepository,
        INebimQueryParameterRepository nebimQueryParameterRepository)
    {
        _nebimQueryRepository = nebimQueryRepository;
        _nebimQueryCategoryRepository = nebimQueryCategoryRepository;
        _nebimQueryCategoryMapRepository = nebimQueryCategoryMapRepository;
        _nebimQueryParameterRepository = nebimQueryParameterRepository;
    }

    public async Task<PagedResult<NebimQueryResponse>> GetPagedAsync(PaginationRequest request)
    {
        var query = _nebimQueryRepository
            .GetAll(tracking: false)
            .Include(x => x.CategoryMappings)
                .ThenInclude(x => x.NebimQueryCategory)
            .Include(x => x.Parameters)
            .AsQueryable();

        if (request.CompanyId != Guid.Empty)
            query = query.Where(x => x.CompanyId == null || x.CompanyId == request.CompanyId);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var search = request.SearchTerm.ToLowerInvariant();
            query = query.Where(x =>
                x.QueryKey.ToLower().Contains(search) ||
                x.ToolName.ToLower().Contains(search) ||
                x.CategoryMappings.Any(m =>
                    m.NebimQueryCategory.Name.ToLower().Contains(search) ||
                    ((m.NebimQueryCategory.Keywords ?? string.Empty).ToLower().Contains(search))));
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync();

        return PagedResult<NebimQueryResponse>.Create(items.Select(MapQuery).ToList(), request.PageNumber, request.PageSize, totalCount);
    }

    public async Task<List<NebimQueryCategoryResponse>> GetCategoriesAsync()
    {
        var categories = await _nebimQueryCategoryRepository
            .GetWhere(x => x.IsActive, tracking: false)
            .OrderBy(x => x.Name)
            .ToListAsync();

        return categories.Select(MapCategory).ToList();
    }

    public async Task<NebimQueryCategoryResponse> GetCategoryByIdAsync(Guid id)
    {
        var category = await _nebimQueryCategoryRepository
            .GetWhere(x => x.Id == id, tracking: false)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException($"Nebim query category not found: {id}");

        return MapCategory(category);
    }

    public async Task<NebimQueryCategoryResponse> CreateCategoryAsync(CreateNebimQueryCategoryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Category name is required.", nameof(request));

        var normalizedName = request.Name.Trim();
        var hasDuplicate = await _nebimQueryCategoryRepository
            .GetWhere(x => x.Name.ToLower() == normalizedName.ToLower(), tracking: false)
            .AnyAsync();

        if (hasDuplicate)
            throw new InvalidOperationException($"Nebim query category already exists: {normalizedName}");

        var now = DateTime.Now;
        var category = new NebimQueryCategory
        {
            Id = Guid.NewGuid(),
            Name = normalizedName,
            Description = NormalizeOptionalText(request.Description),
            Keywords = NormalizeOptionalText(request.Keywords),
            IsActive = request.IsActive,
            CreatedDate = now,
            UpdatedDate = now
        };

        await _nebimQueryCategoryRepository.AddAsync(category);
        await _nebimQueryCategoryRepository.SaveChangesAsync();

        return MapCategory(category);
    }

    public async Task UpdateCategoryAsync(Guid id, UpdateNebimQueryCategoryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("Category name is required.", nameof(request));

        var category = await _nebimQueryCategoryRepository.GetByIdAsync(id)
            ?? throw new InvalidOperationException($"Nebim query category not found: {id}");

        var normalizedName = request.Name.Trim();
        var hasDuplicate = await _nebimQueryCategoryRepository
            .GetWhere(x => x.Id != id && x.Name.ToLower() == normalizedName.ToLower(), tracking: false)
            .AnyAsync();

        if (hasDuplicate)
            throw new InvalidOperationException($"Nebim query category already exists: {normalizedName}");

        category.Name = normalizedName;
        category.Description = NormalizeOptionalText(request.Description);
        category.Keywords = NormalizeOptionalText(request.Keywords);
        category.IsActive = request.IsActive;
        category.UpdatedDate = DateTime.Now;

        _nebimQueryCategoryRepository.Update(category);
        await _nebimQueryCategoryRepository.SaveChangesAsync();
    }

    public async Task DeleteCategoryAsync(Guid id)
    {
        var category = await _nebimQueryCategoryRepository.GetByIdAsync(id)
            ?? throw new InvalidOperationException($"Nebim query category not found: {id}");

        _nebimQueryCategoryRepository.Remove(category);
        await _nebimQueryCategoryRepository.SaveChangesAsync();
    }

    public async Task<NebimQueryResponse> GetByIdAsync(Guid id)
    {
        var entity = await _nebimQueryRepository
            .GetWhere(x => x.Id == id, tracking: false)
            .Include(x => x.CategoryMappings)
                .ThenInclude(x => x.NebimQueryCategory)
            .Include(x => x.Parameters)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException($"Nebim query not found: {id}");

        return MapQuery(entity);
    }

    public async Task<List<NebimQueryResponse>> GetByCompanyIdAsync(Guid companyId)
    {
        var entities = await _nebimQueryRepository
            .GetWhere(x => x.CompanyId == null || x.CompanyId == companyId, tracking: false)
            .Include(x => x.CategoryMappings)
                .ThenInclude(x => x.NebimQueryCategory)
            .Include(x => x.Parameters)
            .OrderByDescending(x => x.CreatedDate)
            .ToListAsync();

        return entities.Select(MapQuery).ToList();
    }

    public async Task<NebimQueryResponse> CreateAsync(CreateNebimQueryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var entity = new NebimQuery
        {
            Id = Guid.NewGuid(),
            CompanyId = request.CompanyId,
            QueryKey = request.QueryKey,
            ToolName = request.ToolName,
            ToolDescription = request.ToolDescription,
            QueryText = request.QueryText,
            ResultMode = request.ResultMode,
            RouteType = request.RouteType,
            SchemaJson = request.SchemaJson,
            ExamplePrompt = request.ExamplePrompt,
            IsActive = request.IsActive,
            IsReadOnly = request.IsReadOnly,
            TimeoutSeconds = request.TimeoutSeconds,
            MaxRows = request.MaxRows,
            ProcedureName = request.ProcedureName,
            CreatedDate = DateTime.Now,
            UpdatedDate = DateTime.Now
        };

        await AddCategoryMappingsAsync(entity.Id, request.CategoryIds);
        await _nebimQueryRepository.AddAsync(entity);
        await _nebimQueryRepository.SaveChangesAsync();

        entity.CategoryMappings = await LoadCategoryMappingsAsync(entity.Id);
        return MapQuery(entity);
    }

    public async Task UpdateAsync(Guid id, UpdateNebimQueryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var entity = await _nebimQueryRepository.GetByIdAsync(id)
            ?? throw new InvalidOperationException($"Nebim query not found: {id}");

        entity.CompanyId = request.CompanyId;
        entity.QueryKey = request.QueryKey;
        entity.ToolName = request.ToolName;
        entity.ToolDescription = request.ToolDescription;
        entity.QueryText = request.QueryText;
        entity.ResultMode = request.ResultMode;
        entity.RouteType = request.RouteType;
        entity.SchemaJson = request.SchemaJson;
        entity.ExamplePrompt = request.ExamplePrompt;
        entity.IsActive = request.IsActive;
        entity.IsReadOnly = request.IsReadOnly;
        entity.TimeoutSeconds = request.TimeoutSeconds;
        entity.MaxRows = request.MaxRows;
        entity.ProcedureName = request.ProcedureName;
        entity.UpdatedDate = DateTime.Now;

        await ReplaceCategoryMappingsAsync(entity.Id, request.CategoryIds);
        _nebimQueryRepository.Update(entity);
        await _nebimQueryRepository.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid id)
    {
        var entity = await _nebimQueryRepository.GetByIdAsync(id)
            ?? throw new InvalidOperationException($"Nebim query not found: {id}");

        _nebimQueryRepository.Remove(entity);
        await _nebimQueryRepository.SaveChangesAsync();
    }

    public async Task<List<NebimQueryParameterResponse>> GetParametersByQueryIdAsync(Guid nebimQueryId)
    {
        var items = await _nebimQueryParameterRepository
            .GetWhere(x => x.NebimQueryId == nebimQueryId, tracking: false)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        return items.Select(MapParameter).ToList();
    }

    public async Task<NebimQueryParameterResponse> CreateParameterAsync(CreateNebimQueryParameterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var entity = new NebimQueryParameter
        {
            Id = Guid.NewGuid(),
            NebimQueryId = request.NebimQueryId,
            ParameterName = request.ParameterName,
            JsonName = request.JsonName,
            DataType = request.DataType,
            Description = request.Description,
            IsRequired = request.IsRequired,
            DefaultValue = request.DefaultValue,
            SortOrder = request.SortOrder,
            CreatedDate = DateTime.Now,
            UpdatedDate = DateTime.Now
        };

        await _nebimQueryParameterRepository.AddAsync(entity);
        await _nebimQueryParameterRepository.SaveChangesAsync();
        return MapParameter(entity);
    }

    public async Task UpdateParameterAsync(Guid id, UpdateNebimQueryParameterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var entity = await _nebimQueryParameterRepository.GetByIdAsync(id)
            ?? throw new InvalidOperationException($"Nebim query parameter not found: {id}");

        entity.NebimQueryId = request.NebimQueryId;
        entity.ParameterName = request.ParameterName;
        entity.JsonName = request.JsonName;
        entity.DataType = request.DataType;
        entity.Description = request.Description;
        entity.IsRequired = request.IsRequired;
        entity.DefaultValue = request.DefaultValue;
        entity.SortOrder = request.SortOrder;
        entity.UpdatedDate = DateTime.Now;

        _nebimQueryParameterRepository.Update(entity);
        await _nebimQueryParameterRepository.SaveChangesAsync();
    }

    public async Task DeleteParameterAsync(Guid id)
    {
        var entity = await _nebimQueryParameterRepository.GetByIdAsync(id)
            ?? throw new InvalidOperationException($"Nebim query parameter not found: {id}");

        _nebimQueryParameterRepository.Remove(entity);
        await _nebimQueryParameterRepository.SaveChangesAsync();
    }

    private static NebimQueryResponse MapQuery(NebimQuery entity)
    {
        return new NebimQueryResponse(
            entity.Id,
            entity.CompanyId,
            entity.QueryKey,
            entity.ToolName,
            entity.ToolDescription,
            entity.QueryText,
            entity.ResultMode,
            entity.RouteType,
            entity.SchemaJson,
            entity.ExamplePrompt,
            entity.IsActive,
            entity.IsReadOnly,
            entity.TimeoutSeconds,
            entity.MaxRows,
            entity.ProcedureName,
            entity.CreatedDate,
            entity.UpdatedDate,
            entity.CategoryMappings
                .Where(x => x.NebimQueryCategory.IsActive)
                .OrderBy(x => x.NebimQueryCategory.Name)
                .Select(x => MapCategory(x.NebimQueryCategory))
                .ToList(),
            entity.Parameters.OrderBy(x => x.SortOrder).Select(MapParameter).ToList());
    }

    private static NebimQueryCategoryResponse MapCategory(NebimQueryCategory entity)
    {
        return new NebimQueryCategoryResponse(
            entity.Id,
            entity.Name,
            entity.Description,
            entity.Keywords,
            entity.IsActive);
    }

    private static NebimQueryParameterResponse MapParameter(NebimQueryParameter entity)
    {
        return new NebimQueryParameterResponse(
            entity.Id,
            entity.NebimQueryId,
            entity.ParameterName,
            entity.JsonName,
            entity.DataType,
            entity.Description,
            entity.IsRequired,
            entity.DefaultValue,
            entity.SortOrder,
            entity.CreatedDate,
            entity.UpdatedDate);
    }

    private static string? NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    private async Task AddCategoryMappingsAsync(Guid nebimQueryId, List<Guid>? categoryIds)
    {
        var resolvedCategoryIds = await ResolveValidCategoryIdsAsync(categoryIds);
        if (resolvedCategoryIds.Count == 0)
            return;

        var now = DateTime.Now;
        var mappings = resolvedCategoryIds.Select(categoryId => new NebimQueryCategoryMap
        {
            Id = Guid.NewGuid(),
            NebimQueryId = nebimQueryId,
            NebimQueryCategoryId = categoryId,
            CreatedDate = now,
            UpdatedDate = now
        });

        await _nebimQueryCategoryMapRepository.AddRangeAsync(mappings);
    }

    private async Task ReplaceCategoryMappingsAsync(Guid nebimQueryId, List<Guid>? categoryIds)
    {
        var existingMappings = await _nebimQueryCategoryMapRepository
            .GetWhere(x => x.NebimQueryId == nebimQueryId)
            .ToListAsync();

        if (existingMappings.Count > 0)
            _nebimQueryCategoryMapRepository.RemoveRange(existingMappings);

        await AddCategoryMappingsAsync(nebimQueryId, categoryIds);
    }

    private async Task<List<Guid>> ResolveValidCategoryIdsAsync(List<Guid>? categoryIds)
    {
        var requestedCategoryIds = (categoryIds ?? [])
            .Where(x => x != Guid.Empty)
            .Distinct()
            .ToList();

        if (requestedCategoryIds.Count == 0)
            return [];

        var validCategoryIds = await _nebimQueryCategoryRepository
            .GetWhere(x => x.IsActive && requestedCategoryIds.Contains(x.Id), tracking: false)
            .Select(x => x.Id)
            .ToListAsync();

        if (validCategoryIds.Count != requestedCategoryIds.Count)
            throw new InvalidOperationException("One or more Nebim query categories were not found or are inactive.");

        return validCategoryIds;
    }

    private Task<List<NebimQueryCategoryMap>> LoadCategoryMappingsAsync(Guid nebimQueryId)
    {
        return _nebimQueryCategoryMapRepository
            .GetWhere(x => x.NebimQueryId == nebimQueryId, tracking: false)
            .Include(x => x.NebimQueryCategory)
            .ToListAsync();
    }
}
