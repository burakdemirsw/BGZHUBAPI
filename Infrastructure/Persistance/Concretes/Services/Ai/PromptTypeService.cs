using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.PromptType;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class PromptTypeService : IPromptTypeService
    {
        private readonly IPromptTypeRepository _repository;

        public PromptTypeService(IPromptTypeRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<PromptTypeResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<PromptTypeResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.PromptTypeNotFound;

            return MapToResponse(entity);
        }

        public async Task<PromptTypeResponse> CreateAsync(CreatePromptTypeRequest request)
        {
            var entity = new PromptType
            {
                Id = Guid.NewGuid(),
                Type = request.Type,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdatePromptTypeRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.PromptTypeNotFound;

            entity.Type = request.Type;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.UtcNow;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.PromptTypeNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static PromptTypeResponse MapToResponse(PromptType entity) =>
            new(entity.Id, entity.Type, entity.IsBlocked, entity.CreatedDate, entity.UpdatedDate);
    }
}
