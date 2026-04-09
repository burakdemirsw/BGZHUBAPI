using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.AwsS3Setting;
using Application.Repositories;
using Application.Services.Settings;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Settings
{
    public class AwsS3SettingService : IAwsS3SettingService
    {
        private readonly IAwsS3SettingRepository _repository;

        public AwsS3SettingService(IAwsS3SettingRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<AwsS3SettingResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        public async Task<AwsS3SettingResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.AwsS3SettingNotFound;

            return MapToResponse(entity);
        }

        public async Task<AwsS3SettingResponse> CreateAsync(CreateAwsS3SettingRequest request)
        {
            var entity = new AwsS3Setting
            {
                Id = Guid.NewGuid(),
                Region = request.Region,
                BucketName = request.BucketName,
                AccessKey = request.AccessKey,
                SecretKey = request.SecretKey,
                IsActive = request.IsActive,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateAwsS3SettingRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.AwsS3SettingNotFound;

            entity.Region = request.Region;
            entity.BucketName = request.BucketName;
            entity.AccessKey = request.AccessKey;
            entity.SecretKey = request.SecretKey;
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
                throw AppErrors.AwsS3SettingNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static AwsS3SettingResponse MapToResponse(AwsS3Setting entity)
        {
            return new AwsS3SettingResponse(
                entity.Id,
                entity.Region,
                entity.BucketName,
                entity.AccessKey,
                entity.SecretKey,
                entity.IsActive,
                entity.IsBlocked,
                entity.CreatedDate,
                entity.UpdatedDate);
        }
    }
}
