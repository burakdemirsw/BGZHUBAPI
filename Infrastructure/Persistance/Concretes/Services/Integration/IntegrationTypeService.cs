using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.IntegrationType;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class IntegrationTypeService : IIntegrationTypeService
    {
        private readonly IIntegrationTypeRepository _integrationTypeRepository;

        public IntegrationTypeService(IIntegrationTypeRepository integrationTypeRepository)
        {
            _integrationTypeRepository = integrationTypeRepository;
        }

        public async Task<PagedResult<IntegrationTypeResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _integrationTypeRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(t =>
                    t.IntegrationTypeCode.ToLower().Contains(searchTerm) ||
                    t.Name.ToLower().Contains(searchTerm) ||
                    (t.Description != null && t.Description.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "code" => request.SortDescending
                    ? query.OrderByDescending(t => t.IntegrationTypeCode)
                    : query.OrderBy(t => t.IntegrationTypeCode),
                "name" => request.SortDescending
                    ? query.OrderByDescending(t => t.Name)
                    : query.OrderBy(t => t.Name),
                "createddate" => request.SortDescending
                    ? query.OrderByDescending(t => t.CreatedDate)
                    : query.OrderBy(t => t.CreatedDate),
                _ => query.OrderBy(t => t.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(t => MapToResponse(t))
                .ToListAsync();

            return PagedResult<IntegrationTypeResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<IntegrationTypeResponse> GetByIdAsync(Guid id)
        {
            var integrationType = await _integrationTypeRepository.GetByIdAsync(id);
            if (integrationType is null)
                throw AppErrors.IntegrationTypeNotFound;

            return MapToResponse(integrationType);
        }

        public async Task<IntegrationTypeResponse> GetByCodeAsync(string integrationTypeCode)
        {
            var integrationType = await _integrationTypeRepository
                .GetSingleAsync(t => t.IntegrationTypeCode == integrationTypeCode, tracking: false);
            if (integrationType is null)
                throw AppErrors.IntegrationTypeNotFound;

            return MapToResponse(integrationType);
        }

        public async Task<IntegrationTypeResponse> CreateAsync(CreateIntegrationTypeRequest request)
        {
            var integrationType = new IntegrationType
            {
                Id = Guid.NewGuid(),
                IntegrationTypeCode = request.IntegrationTypeCode,
                Name = request.Name,
                Description = request.Description,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _integrationTypeRepository.AddAsync(integrationType);
            await _integrationTypeRepository.SaveChangesAsync();

            return MapToResponse(integrationType);
        }

        public async Task UpdateAsync(Guid id, UpdateIntegrationTypeRequest request)
        {
            var integrationType = await _integrationTypeRepository.GetByIdAsync(id);
            if (integrationType is null)
                throw AppErrors.IntegrationTypeNotFound;

            integrationType.IntegrationTypeCode = request.IntegrationTypeCode;
            integrationType.Name = request.Name;
            integrationType.Description = request.Description;
            integrationType.IsBlocked = request.IsBlocked;
            integrationType.UpdatedDate = DateTime.UtcNow;

            _integrationTypeRepository.Update(integrationType);
            await _integrationTypeRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var integrationType = await _integrationTypeRepository.GetByIdAsync(id);
            if (integrationType is null)
                throw AppErrors.IntegrationTypeNotFound;

            _integrationTypeRepository.Remove(integrationType);
            await _integrationTypeRepository.SaveChangesAsync();
        }

        private static IntegrationTypeResponse MapToResponse(IntegrationType t)
        {
            return new IntegrationTypeResponse(
                t.Id, t.IntegrationTypeCode, t.Name, t.Description,
                t.IsBlocked, t.CreatedDate, t.UpdatedDate);
        }
    }
}
