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

namespace Persistance.Concretes.Services.Nebim;

/// <summary>
/// Nebim query catalog yönetim servisi.
/// </summary>
public sealed class NebimQueryCatalogService : INebimQueryCatalogService
{
    private readonly INebimQueryRepository _nebimQueryRepository;
    private readonly INebimQueryParameterRepository _nebimQueryParameterRepository;

    public NebimQueryCatalogService(
        INebimQueryRepository nebimQueryRepository,
        INebimQueryParameterRepository nebimQueryParameterRepository)
    {
        _nebimQueryRepository = nebimQueryRepository;
        _nebimQueryParameterRepository = nebimQueryParameterRepository;
    }

    public async Task<PagedResult<NebimQueryResponse>> GetPagedAsync(PaginationRequest request)
    {
        var query = _nebimQueryRepository
            .GetAll(tracking: false)
            .Include(x => x.Parameters)
            .AsQueryable();

        if (request.CompanyId != Guid.Empty)
            query = query.Where(x => x.CompanyId == null || x.CompanyId == request.CompanyId);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var search = request.SearchTerm.ToLowerInvariant();
            query = query.Where(x => x.QueryKey.ToLower().Contains(search) || x.ToolName.ToLower().Contains(search));
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync();

        return PagedResult<NebimQueryResponse>.Create(items.Select(MapQuery).ToList(), request.PageNumber, request.PageSize, totalCount);
    }

    public async Task<NebimQueryResponse> GetByIdAsync(Guid id)
    {
        var entity = await _nebimQueryRepository
            .GetWhere(x => x.Id == id, tracking: false)
            .Include(x => x.Parameters)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException($"Nebim query not found: {id}");

        return MapQuery(entity);
    }

    public async Task<List<NebimQueryResponse>> GetByCompanyIdAsync(Guid companyId)
    {
        var entities = await _nebimQueryRepository
            .GetWhere(x => x.CompanyId == null || x.CompanyId == companyId, tracking: false)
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
            CreatedDate = DateTime.Now,
            UpdatedDate = DateTime.Now
        };

        await _nebimQueryRepository.AddAsync(entity);
        await _nebimQueryRepository.SaveChangesAsync();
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
        entity.UpdatedDate = DateTime.Now;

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
            entity.CreatedDate,
            entity.UpdatedDate,
            entity.Parameters.OrderBy(x => x.SortOrder).Select(MapParameter).ToList());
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
}
