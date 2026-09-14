using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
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

        public async Task<PagedResult<AiSettingResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _aiSettingRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(s => s.SettingDescription.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "settingdescription" => request.SortDescending ? query.OrderByDescending(s => s.SettingDescription) : query.OrderBy(s => s.SettingDescription),
                "createddate" => request.SortDescending ? query.OrderByDescending(s => s.CreatedDate) : query.OrderBy(s => s.CreatedDate),
                _ => query.OrderBy(s => s.SettingDescription)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(s => MapToResponse(s))
                .ToListAsync();

            return PagedResult<AiSettingResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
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
                AiModelId = request.AiModelId,
                SettingDescription = request.SettingDescription,
                Definition = request.Definition,
                Value = request.Value,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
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
            setting.AiModelId = request.AiModelId;
            setting.Definition = request.Definition;
            setting.Value = request.Value;
            setting.IsBlocked = request.IsBlocked;
            setting.UpdatedDate = DateTime.Now;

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
                setting.AiModelId,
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
