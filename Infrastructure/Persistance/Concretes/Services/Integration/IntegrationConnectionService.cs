using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.IntegrationConnection;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class IntegrationConnectionService : IIntegrationConnectionService
    {
        private readonly IIntegrationConnectionRepository _repository;

        public IntegrationConnectionService(IIntegrationConnectionRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<IntegrationConnectionResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<PagedResult<IntegrationConnectionResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(c =>
                    c.Name.ToLower().Contains(searchTerm) ||
                    c.Url.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending
                    ? query.OrderByDescending(c => c.Name)
                    : query.OrderBy(c => c.Name),
                "url" => request.SortDescending
                    ? query.OrderByDescending(c => c.Url)
                    : query.OrderBy(c => c.Url),
                "createddate" => request.SortDescending
                    ? query.OrderByDescending(c => c.CreatedDate)
                    : query.OrderBy(c => c.CreatedDate),
                _ => query.OrderBy(c => c.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(c => MapToResponse(c))
                .ToListAsync();

            return PagedResult<IntegrationConnectionResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<IntegrationConnectionResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.IntegrationConnectionNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<IntegrationConnectionResponse>> GetByIntegrationIdAsync(Guid integrationId)
        {
            var items = await _repository
                .GetWhere(c => c.IntegrationId == integrationId, tracking: false)
                .OrderBy(c => c.Name)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<List<IntegrationConnectionResponse>> GetByConnectionTypeIdAsync(Guid connectionTypeId)
        {
            var items = await _repository
                .GetWhere(c => c.ConnectionTypeId == connectionTypeId, tracking: false)
                .OrderBy(c => c.Name)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<IntegrationConnectionResponse> CreateAsync(CreateIntegrationConnectionRequest request)
        {
            var entity = new IntegrationConnection
            {
                Id = Guid.NewGuid(),
                IntegrationId = request.IntegrationId,
                ConnectionTypeId = request.ConnectionTypeId,
                CompanyId = request.CompanyId,
                Name = request.Name,
                Url = request.Url,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateIntegrationConnectionRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.IntegrationConnectionNotFound;

            entity.IntegrationId = request.IntegrationId;
            entity.ConnectionTypeId = request.ConnectionTypeId;
            entity.CompanyId = request.CompanyId;
            entity.Name = request.Name;
            entity.Url = request.Url;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.UtcNow;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.IntegrationConnectionNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static IntegrationConnectionResponse MapToResponse(IntegrationConnection c)
        {
            return new IntegrationConnectionResponse(
                c.Id, c.IntegrationId, c.ConnectionTypeId, c.CompanyId, c.Name, c.Url,
                c.IsBlocked, c.CreatedDate, c.UpdatedDate);
        }
    }
}
