using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Application.DTOs.Common;
using Application.DTOs.Neighbourhood;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services;

public class NeighbourhoodService : INeighbourhoodService
{
    private readonly INeighbourhoodRepository _repository;

    public NeighbourhoodService(INeighbourhoodRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResult<NeighbourhoodResponse>> GetPagedAsync(PaginationRequest request)
    {
        var query = _repository.GetAll(tracking: false).AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLowerInvariant();
            query = query.Where(x => x.Name.ToLower().Contains(searchTerm));
        }

        var totalCount = await query.CountAsync();

        query = request.SortBy?.ToLowerInvariant() switch
        {
            "name" => request.SortDescending ? query.OrderByDescending(x => x.Name) : query.OrderBy(x => x.Name),
            "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
            _ => query.OrderBy(x => x.Name)
        };

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => MapToResponse(x))
            .ToListAsync();

        return PagedResult<NeighbourhoodResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
    }

    public async Task<NeighbourhoodResponse> GetByIdAsync(Guid id)
    {
        var entity = await _repository.GetByIdAsync(id);
        if (entity is null)
            throw AppErrors.NeighbourhoodNotFound;

        return MapToResponse(entity);
    }

    public async Task<List<NeighbourhoodResponse>> GetByDistrictIdAsync(Guid districtId)
    {
        var items = await _repository
            .GetWhere(x => x.DistrictId == districtId && x.IsActive, tracking: false)
            .OrderBy(x => x.Name)
            .ToListAsync();

        return items.Select(MapToResponse).ToList();
    }

    public async Task<NeighbourhoodResponse> CreateAsync(CreateNeighbourhoodRequest request)
    {
        var entity = new Neighbourhood
        {
            Id = Guid.NewGuid(),
            DistrictId = request.DistrictId,
            Name = request.Name,
            IsActive = request.IsActive,
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };

        await _repository.AddAsync(entity);
        await _repository.SaveChangesAsync();

        return MapToResponse(entity);
    }

    public async Task UpdateAsync(Guid id, UpdateNeighbourhoodRequest request)
    {
        var entity = await _repository.GetByIdAsync(id);
        if (entity is null)
            throw AppErrors.NeighbourhoodNotFound;

        entity.DistrictId = request.DistrictId;
        entity.Name = request.Name;
        entity.IsActive = request.IsActive;
        entity.UpdatedDate = DateTime.UtcNow;

        _repository.Update(entity);
        await _repository.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid id)
    {
        var entity = await _repository.GetByIdAsync(id);
        if (entity is null)
            throw AppErrors.NeighbourhoodNotFound;

        _repository.Remove(entity);
        await _repository.SaveChangesAsync();
    }

    private static NeighbourhoodResponse MapToResponse(Neighbourhood x)
    {
        return new NeighbourhoodResponse(
            x.Id, x.DistrictId, x.Name, x.IsActive,
            x.CreatedDate, x.UpdatedDate);
    }
}
