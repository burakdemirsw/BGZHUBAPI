using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.AiSetting;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class AiSettingService : IAiSettingService
    {
        private readonly IAiSettingRepository _aiSettingRepository;

        public AiSettingService(IAiSettingRepository aiSettingRepository)
        {
            _aiSettingRepository = aiSettingRepository;
        }

        public async Task<List<AiSettingResponse>> GetAllAsync()
        {
            var settings = await _aiSettingRepository.GetAll(tracking: false).ToListAsync();
            return settings.Select(MapToResponse).ToList();
        }

        public async Task<AiSettingResponse> GetByIdAsync(Guid id)
        {
            var setting = await _aiSettingRepository.GetByIdAsync(id);
            if (setting is null)
                throw AppErrors.AiSettingNotFound;

            return MapToResponse(setting);
        }

        public async Task<AiSettingResponse> CreateAsync(CreateAiSettingRequest request)
        {
            var setting = new AiSetting
            {
                Id = Guid.NewGuid(),
                SettingDescription = request.SettingDescription,
                Definition = request.Definition,
                Value = request.Value,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _aiSettingRepository.AddAsync(setting);
            await _aiSettingRepository.SaveChangesAsync();

            return MapToResponse(setting);
        }

        public async Task UpdateAsync(Guid id, UpdateAiSettingRequest request)
        {
            var setting = await _aiSettingRepository.GetByIdAsync(id);
            if (setting is null)
                throw AppErrors.AiSettingNotFound;

            setting.SettingDescription = request.SettingDescription;
            setting.Definition = request.Definition;
            setting.Value = request.Value;
            setting.IsBlocked = request.IsBlocked;
            setting.UpdatedDate = DateTime.UtcNow;

            _aiSettingRepository.Update(setting);
            await _aiSettingRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var setting = await _aiSettingRepository.GetByIdAsync(id);
            if (setting is null)
                throw AppErrors.AiSettingNotFound;

            _aiSettingRepository.Remove(setting);
            await _aiSettingRepository.SaveChangesAsync();
        }

        private static AiSettingResponse MapToResponse(AiSetting setting)
        {
            return new AiSettingResponse(
                setting.Id,
                setting.SettingDescription,
                setting.Definition,
                setting.Value,
                setting.IsBlocked,
                setting.CreatedDate,
                setting.UpdatedDate
            );
        }
    }
}
