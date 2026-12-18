using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Repositories;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;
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
        var procedureName = RequireProcedureName(request.ProcedureName);

        var entity = new NebimQuery
        {
            Id = Guid.NewGuid(),
            // Araçlar bütün firmalar için ortaktır; firmaya özel kayıt ekrandan açılmaz.
            CompanyId = null,
            ToolName = request.ToolName.Trim(),
            ToolDescription = request.ToolDescription,
            SchemaJson = request.SchemaJson,
            IsActive = request.IsActive,
            ProcedureName = procedureName,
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

        var procedureName = RequireProcedureName(request.ProcedureName);
        var entity = await _nebimQueryRepository.GetByIdAsync(id)
            ?? throw new InvalidOperationException($"Nebim query not found: {id}");

        entity.ToolName = request.ToolName.Trim();
        entity.ToolDescription = request.ToolDescription;
        entity.SchemaJson = request.SchemaJson;
        entity.IsActive = request.IsActive;
        entity.ProcedureName = procedureName;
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
            entity.ToolName,
            entity.ToolDescription,
            entity.SchemaJson,
            entity.IsActive,
            entity.ProcedureName,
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

    // Nebim sorguları yalnızca Integrator RunProc ile çalışır; ProcName olmayan sorgu çalıştırılamaz.
    private static string RequireProcedureName(string? procedureName)
    {
        if (string.IsNullOrWhiteSpace(procedureName))
            throw AppErrors.NebimProcNameRequired;

        return procedureName.Trim();
    }
}
