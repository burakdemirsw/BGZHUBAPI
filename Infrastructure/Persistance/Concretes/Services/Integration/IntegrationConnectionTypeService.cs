using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.IntegrationConnectionType;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class IntegrationConnectionTypeService : IIntegrationConnectionTypeService
    {
        private readonly IIntegrationConnectionTypeRepository _repository;

        public IntegrationConnectionTypeService(IIntegrationConnectionTypeRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<IntegrationConnectionTypeResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(t => MapToResponse(t)).ToList();
        }

        public async Task<IntegrationConnectionTypeResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.IntegrationConnectionTypeNotFound;

            return MapToResponse(entity);
        }

        public async Task<IntegrationConnectionTypeResponse> GetByCodeAsync(string connectionTypeCode)
        {
            var entity = await _repository
                .GetSingleAsync(t => t.ConnectionTypeCode == connectionTypeCode, tracking: false);
            if (entity is null)
                throw AppErrors.IntegrationConnectionTypeNotFound;

            return MapToResponse(entity);
        }

        public async Task<IntegrationConnectionTypeResponse> CreateAsync(CreateIntegrationConnectionTypeRequest request)
        {
            var entity = new IntegrationConnectionType
            {
                Id = Guid.NewGuid(),
                ConnectionTypeCode = request.ConnectionTypeCode,
                Name = request.Name,
                Description = request.Description,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateIntegrationConnectionTypeRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.IntegrationConnectionTypeNotFound;

            entity.ConnectionTypeCode = request.ConnectionTypeCode;
            entity.Name = request.Name;
            entity.Description = request.Description;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.UtcNow;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.IntegrationConnectionTypeNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static IntegrationConnectionTypeResponse MapToResponse(IntegrationConnectionType t)
        {
            return new IntegrationConnectionTypeResponse(
                t.Id, t.ConnectionTypeCode, t.Name, t.Description,
                t.IsBlocked, t.CreatedDate, t.UpdatedDate);
        }
    }
}
