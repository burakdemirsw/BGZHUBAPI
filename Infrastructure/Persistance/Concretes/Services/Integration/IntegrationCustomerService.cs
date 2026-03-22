using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Application.DTOs.Common;
using Application.DTOs.IntegrationCustomer;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services;

public class IntegrationCustomerService : IIntegrationCustomerService
{
    private readonly IIntegrationCustomerRepository _repository;

    public IntegrationCustomerService(IIntegrationCustomerRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResult<IntegrationCustomerResponse>> GetAllAsync(IntegrationCustomerFilterRequest filter)
    {
        var query = _repository
            .GetAll(tracking: false)
            .Include(x => x.Company)
            .Include(x => x.IntegrationUser)
                .ThenInclude(iu => iu.Integration)
            .Include(x => x.IntegrationUser)
                .ThenInclude(iu => iu.User)
            .Include(x => x.Customer)
            .AsQueryable();

        if (filter.CompanyId.HasValue)
            query = query.Where(x => x.CompanyId == filter.CompanyId.Value);

        if (filter.IntegrationUserId.HasValue)
            query = query.Where(x => x.IntegrationUserId == filter.IntegrationUserId.Value);

        if (filter.CustomerId.HasValue)
            query = query.Where(x => x.CustomerId == filter.CustomerId.Value);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var responses = items.Select(MapToResponse).ToList();

        return PagedResult<IntegrationCustomerResponse>.Create(responses, filter.PageNumber, filter.PageSize, totalCount);
    }

    public async Task<IntegrationCustomerResponse> GetByIdAsync(Guid id)
    {
        var entity = await _repository
            .GetWhere(x => x.Id == id, tracking: false)
            .Include(x => x.Company)
            .Include(x => x.IntegrationUser)
                .ThenInclude(iu => iu.Integration)
            .Include(x => x.IntegrationUser)
                .ThenInclude(iu => iu.User)
            .Include(x => x.Customer)
            .FirstOrDefaultAsync();

        if (entity is null)
            throw AppErrors.IntegrationCustomerNotFound;

        return MapToResponse(entity);
    }

    public async Task<List<IntegrationCustomerResponse>> GetByIntegrationUserIdAsync(Guid integrationUserId)
    {
        var items = await _repository
            .GetWhere(x => x.IntegrationUserId == integrationUserId, tracking: false)
            .Include(x => x.Company)
            .Include(x => x.IntegrationUser)
                .ThenInclude(iu => iu.Integration)
            .Include(x => x.IntegrationUser)
                .ThenInclude(iu => iu.User)
            .Include(x => x.Customer)
            .OrderByDescending(x => x.CreatedDate)
            .ToListAsync();

        return items.Select(MapToResponse).ToList();
    }

    public async Task<List<IntegrationCustomerResponse>> GetByCustomerIdAsync(Guid customerId)
    {
        var items = await _repository
            .GetWhere(x => x.CustomerId == customerId, tracking: false)
            .Include(x => x.Company)
            .Include(x => x.IntegrationUser)
                .ThenInclude(iu => iu.Integration)
            .Include(x => x.IntegrationUser)
                .ThenInclude(iu => iu.User)
            .Include(x => x.Customer)
            .OrderByDescending(x => x.CreatedDate)
            .ToListAsync();

        return items.Select(MapToResponse).ToList();
    }

    public async Task<List<IntegrationCustomerResponse>> GetByCompanyIdAsync(Guid companyId)
    {
        var items = await _repository
            .GetWhere(x => x.CompanyId == companyId, tracking: false)
            .Include(x => x.Company)
            .Include(x => x.IntegrationUser)
                .ThenInclude(iu => iu.Integration)
            .Include(x => x.IntegrationUser)
                .ThenInclude(iu => iu.User)
            .Include(x => x.Customer)
            .OrderByDescending(x => x.CreatedDate)
            .ToListAsync();

        return items.Select(MapToResponse).ToList();
    }

    public async Task<IntegrationCustomerResponse?> GetByIntegrationUserAndCustomerAsync(Guid integrationUserId, Guid customerId)
    {
        var entity = await _repository
            .GetSingleAsync(x => x.IntegrationUserId == integrationUserId && x.CustomerId == customerId, tracking: false);

        return entity is null ? null : MapToResponse(entity);
    }

    public async Task<IntegrationCustomerResponse> CreateAsync(CreateIntegrationCustomerRequest request)
    {
        // Check if already exists (unique constraint)
        var existing = await _repository
            .GetSingleAsync(x => x.IntegrationUserId == request.IntegrationUserId && x.CustomerId == request.CustomerId, tracking: false);

        if (existing is not null)
            throw AppErrors.IntegrationCustomerAlreadyExists;

        var entity = new IntegrationCustomer
        {
            Id = Guid.NewGuid(),
            CompanyId = request.CompanyId,
            IntegrationUserId = request.IntegrationUserId,
            CustomerId = request.CustomerId,
            CreatedUserId = request.CreatedUserId,
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };

        await _repository.AddAsync(entity);
        await _repository.SaveChangesAsync();

        return MapToResponse(entity);
    }

    public async Task<List<IntegrationCustomerResponse>> BulkCreateAsync(BulkCreateIntegrationCustomerRequest request)
    {
        var existingCustomerIds = await _repository
            .GetWhere(x => x.IntegrationUserId == request.IntegrationUserId && request.CustomerIds.Contains(x.CustomerId), tracking: false)
            .Select(x => x.CustomerId)
            .ToListAsync();

        var newCustomerIds = request.CustomerIds.Except(existingCustomerIds).ToList();

        if (newCustomerIds.Count == 0)
            return [];

        var entities = newCustomerIds.Select(customerId => new IntegrationCustomer
        {
            Id = Guid.NewGuid(),
            CompanyId = request.CompanyId,
            IntegrationUserId = request.IntegrationUserId,
            CustomerId = customerId,
            CreatedUserId = request.CreatedUserId,
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        }).ToList();

        await _repository.AddRangeAsync(entities);
        await _repository.SaveChangesAsync();

        return entities.Select(MapToResponse).ToList();
    }

    public async Task UpdateAsync(Guid id, UpdateIntegrationCustomerRequest request)
    {
        var entity = await _repository.GetByIdAsync(id);
        if (entity is null)
            throw AppErrors.IntegrationCustomerNotFound;

        // Check unique constraint if IntegrationUserId or CustomerId changed
        if (entity.IntegrationUserId != request.IntegrationUserId || entity.CustomerId != request.CustomerId)
        {
            var existing = await _repository
                .GetSingleAsync(x => x.IntegrationUserId == request.IntegrationUserId && x.CustomerId == request.CustomerId && x.Id != id, tracking: false);

            if (existing is not null)
                throw AppErrors.IntegrationCustomerAlreadyExists;
        }

        entity.CompanyId = request.CompanyId;
        entity.IntegrationUserId = request.IntegrationUserId;
        entity.CustomerId = request.CustomerId;
        entity.UpdatedDate = DateTime.UtcNow;

        _repository.Update(entity);
        await _repository.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid id)
    {
        var entity = await _repository.GetByIdAsync(id);
        if (entity is null)
            throw AppErrors.IntegrationCustomerNotFound;

        _repository.Remove(entity);
        await _repository.SaveChangesAsync();
    }

    public async Task DeleteByIntegrationUserAndCustomerAsync(Guid integrationUserId, Guid customerId)
    {
        var entity = await _repository
            .GetSingleAsync(x => x.IntegrationUserId == integrationUserId && x.CustomerId == customerId, tracking: true);

        if (entity is null)
            throw AppErrors.IntegrationCustomerNotFound;

        _repository.Remove(entity);
        await _repository.SaveChangesAsync();
    }

    private static IntegrationCustomerResponse MapToResponse(IntegrationCustomer entity)
    {
        return new IntegrationCustomerResponse(
            entity.Id,
            entity.CompanyId,
            entity.Company?.Name,
            entity.IntegrationUserId,
            entity.IntegrationUser?.Integration?.IntegrationDescription,
            entity.IntegrationUser?.User?.Name,
            entity.IntegrationUser?.User?.LastName,
            entity.CustomerId,
            entity.Customer?.PlatformUsername,
            entity.Customer?.PlatformName,
            entity.CreatedUserId,
            entity.CreatedDate,
            entity.UpdatedDate);
    }
}
