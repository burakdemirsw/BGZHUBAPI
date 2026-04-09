using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.QdrantSetting;
using Application.Repositories;
using Application.Services.Settings;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Settings
{
    public class QdrantSettingService : IQdrantSettingService
    {
        private readonly IQdrantSettingRepository _repository;

        public QdrantSettingService(IQdrantSettingRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<QdrantSettingResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        public async Task<QdrantSettingResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.QdrantSettingNotFound;

            return MapToResponse(entity);
        }

        public async Task<QdrantSettingResponse> CreateAsync(CreateQdrantSettingRequest request)
        {
            var entity = new QdrantSetting
            {
                Id = Guid.NewGuid(),
                Host = request.Host,
                Port = request.Port,
                ApiKey = request.ApiKey,
                UseHttps = request.UseHttps,
                CollectionName = request.CollectionName,
                EmbeddingDimension = request.EmbeddingDimension,
                IsActive = request.IsActive,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateQdrantSettingRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.QdrantSettingNotFound;

            entity.Host = request.Host;
            entity.Port = request.Port;
            entity.ApiKey = request.ApiKey;
            entity.UseHttps = request.UseHttps;
            entity.CollectionName = request.CollectionName;
            entity.EmbeddingDimension = request.EmbeddingDimension;
            entity.IsActive = request.IsActive;
            entity.IsBlocked = request.IsBlocked;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.QdrantSettingNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static QdrantSettingResponse MapToResponse(QdrantSetting entity)
        {
            return new QdrantSettingResponse(
                entity.Id,
                entity.Host,
                entity.Port,
                entity.ApiKey,
                entity.UseHttps,
                entity.CollectionName,
                entity.EmbeddingDimension,
                entity.IsActive,
                entity.IsBlocked,
                entity.CreatedDate,
                entity.UpdatedDate);
        }
    }
}
