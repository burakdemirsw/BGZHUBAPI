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
            var items = await _repository
                .GetAll(tracking: false)
                .Include(c => c.User)
                .Include(c => c.Company)
                .Include(c => c.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(c => c.ConnectionType)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<PagedResult<IntegrationConnectionResponse>> GetPagedAsync(PaginationRequest request)
        {
            var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
            var pageSize = request.PageSize < 1 ? 20 : request.PageSize;

            var query = _repository
                .GetWhere(c => c.CompanyId == request.CompanyId, tracking: false)
                .Include(c => c.User)
                .Include(c => c.Company)
                .Include(c => c.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(c => c.ConnectionType)
                .AsQueryable();

            var totalCount = await query.CountAsync();

            // DEBUG: SQL sorgusunu logla
            var debugQuery = query
                .OrderByDescending(c => c.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize);
            var sql = debugQuery.ToQueryString();
            System.Diagnostics.Debug.WriteLine("=== IntegrationConnection SQL ===");
            System.Diagnostics.Debug.WriteLine(sql);
            System.Diagnostics.Debug.WriteLine($"=== CompanyId: {request.CompanyId}, PageNumber: {request.PageNumber}, PageSize: {request.PageSize} ===");

            var items = await debugQuery.ToListAsync();

            return PagedResult<IntegrationConnectionResponse>.Create(
                items.Select(MapToResponse).ToList(),
                pageNumber,
                pageSize,
                totalCount);
        }

        public async Task<IntegrationConnectionResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository
                .GetWhere(c => c.Id == id, tracking: false)
                .Include(c => c.User)
                .Include(c => c.Company)
                .Include(c => c.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(c => c.ConnectionType)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.IntegrationConnectionNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<IntegrationConnectionResponse>> GetByIntegrationUserIdAsync(Guid integrationUserId)
        {
            var items = await _repository
                .GetWhere(c => c.IntegrationUserId == integrationUserId, tracking: false)
                .Include(c => c.User)
                .Include(c => c.Company)
                .Include(c => c.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(c => c.ConnectionType)
                .OrderBy(c => c.Name)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<List<IntegrationConnectionResponse>> GetByConnectionTypeIdAsync(Guid connectionTypeId)
        {
            var items = await _repository
                .GetWhere(c => c.ConnectionTypeId == connectionTypeId, tracking: false)
                .Include(c => c.User)
                .Include(c => c.Company)
                .Include(c => c.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(c => c.ConnectionType)
                .OrderBy(c => c.Name)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<List<IntegrationConnectionResponse>> GetByCompanyIdAsync(Guid companyId)
        {
            var items = await _repository
                .GetWhere(c => c.CompanyId == companyId, tracking: false)
                .Include(c => c.User)
                .Include(c => c.Company)
                .Include(c => c.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(c => c.ConnectionType)
                .OrderBy(c => c.Name)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<IntegrationConnectionResponse> CreateAsync(CreateIntegrationConnectionRequest request)
        {
            var entity = new IntegrationConnection
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                IntegrationUserId = request.IntegrationUserId,
                ConnectionTypeId = request.ConnectionTypeId,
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

            entity.UserId = request.UserId;
            entity.CompanyId = request.CompanyId;
            entity.IntegrationUserId = request.IntegrationUserId;
            entity.ConnectionTypeId = request.ConnectionTypeId;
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
                c.Id,
                c.UserId,
                c.User?.Name,
                c.User?.LastName,
                c.CompanyId,
                c.Company?.Name,
                c.IntegrationUserId,
                c.IntegrationUser?.Integration?.IntegrationDescription,
                c.ConnectionTypeId,
                c.ConnectionType?.Name,
                c.ConnectionType?.ConnectionTypeCode,
                c.Name,
                c.Url,
                c.IsBlocked,
                c.CreatedDate,
                c.UpdatedDate);
        }
    }
}
