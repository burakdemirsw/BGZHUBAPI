using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.CloudinarySetting;
using Application.Repositories;
using Application.Services.Settings;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Settings
{
    public class CloudinarySettingService : ICloudinarySettingService
    {
        private readonly ICloudinarySettingRepository _repository;

        public CloudinarySettingService(ICloudinarySettingRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<CloudinarySettingResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        public async Task<CloudinarySettingResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CloudinarySettingNotFound;

            return MapToResponse(entity);
        }

        public async Task<CloudinarySettingResponse> CreateAsync(CreateCloudinarySettingRequest request)
        {
            var entity = new CloudinarySetting
            {
                Id = Guid.NewGuid(),
                CloudName = request.CloudName,
                ApiKey = request.ApiKey,
                ApiSecret = request.ApiSecret,
                IsActive = request.IsActive,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateCloudinarySettingRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.CloudinarySettingNotFound;

            entity.CloudName = request.CloudName;
            entity.ApiKey = request.ApiKey;
            entity.ApiSecret = request.ApiSecret;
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
                throw AppErrors.CloudinarySettingNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static CloudinarySettingResponse MapToResponse(CloudinarySetting entity)
        {
            return new CloudinarySettingResponse(
                entity.Id,
                entity.CloudName,
                entity.ApiKey,
                entity.ApiSecret,
                entity.IsActive,
                entity.IsBlocked,
                entity.CreatedDate,
                entity.UpdatedDate);
        }
    }
}
