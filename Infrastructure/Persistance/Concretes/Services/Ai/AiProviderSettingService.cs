using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.AiProviderSetting;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class AiProviderSettingService : IAiProviderSettingService
    {
        private readonly IAiProviderSettingRepository _aiProviderSettingRepository;

        public AiProviderSettingService(IAiProviderSettingRepository aiProviderSettingRepository)
        {
            _aiProviderSettingRepository = aiProviderSettingRepository;
        }

        public async Task<PagedResult<AiProviderSettingResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _aiProviderSettingRepository.GetAll(tracking: false).AsQueryable();

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending ? query.OrderByDescending(ps => ps.CreatedDate) : query.OrderBy(ps => ps.CreatedDate),
                _ => query.OrderByDescending(ps => ps.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(ps => MapToResponse(ps))
                .ToListAsync();

            return PagedResult<AiProviderSettingResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<AiProviderSettingResponse> GetByIdAsync(Guid id)
        {
            var providerSetting = await _aiProviderSettingRepository.GetByIdAsync(id);
            if (providerSetting is null)
                throw AppErrors.AiProviderSettingNotFound;

            return MapToResponse(providerSetting);
        }

        public async Task<List<AiProviderSettingResponse>> GetByProviderIdAsync(Guid providerId)
        {
            var providerSettings = await _aiProviderSettingRepository
                .GetWhere(ps => ps.AiProviderId == providerId, tracking: false)
                .ToListAsync();
            return providerSettings.Select(MapToResponse).ToList();
        }

        public async Task<List<AiProviderSettingResponse>> GetBySettingIdAsync(Guid settingId)
        {
            var providerSettings = await _aiProviderSettingRepository
                .GetWhere(ps => ps.SettingId == settingId, tracking: false)
                .ToListAsync();
            return providerSettings.Select(MapToResponse).ToList();
        }

        public async Task<AiProviderSettingResponse> CreateAsync(CreateAiProviderSettingRequest request)
        {
            var providerSetting = new AiProviderSetting
            {
                Id = Guid.NewGuid(),
                AiProviderId = request.AiProviderId,
                SettingId = request.SettingId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _aiProviderSettingRepository.AddAsync(providerSetting);
            await _aiProviderSettingRepository.SaveChangesAsync();

            return MapToResponse(providerSetting);
        }

        public async Task UpdateAsync(Guid id, UpdateAiProviderSettingRequest request)
        {
            var providerSetting = await _aiProviderSettingRepository.GetByIdAsync(id);
            if (providerSetting is null)
                throw AppErrors.AiProviderSettingNotFound;

            providerSetting.AiProviderId = request.AiProviderId;
            providerSetting.SettingId = request.SettingId;
            providerSetting.UpdatedDate = DateTime.UtcNow;

            _aiProviderSettingRepository.Update(providerSetting);
            await _aiProviderSettingRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var providerSetting = await _aiProviderSettingRepository.GetByIdAsync(id);
            if (providerSetting is null)
                throw AppErrors.AiProviderSettingNotFound;

            _aiProviderSettingRepository.Remove(providerSetting);
            await _aiProviderSettingRepository.SaveChangesAsync();
        }

        private static AiProviderSettingResponse MapToResponse(AiProviderSetting providerSetting)
        {
            return new AiProviderSettingResponse(
                providerSetting.Id,
                providerSetting.AiProviderId,
                providerSetting.SettingId,
                providerSetting.CreatedDate,
                providerSetting.UpdatedDate
            );
        }
    }
}
