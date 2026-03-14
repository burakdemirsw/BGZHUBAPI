using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.AiProvider;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class AiProviderService : IAiProviderService
    {
        private readonly IAiProviderRepository _aiProviderRepository;

        public AiProviderService(IAiProviderRepository aiProviderRepository)
        {
            _aiProviderRepository = aiProviderRepository;
        }

        public async Task<List<AiProviderResponse>> GetAllAsync()
        {
            var providers = await _aiProviderRepository.GetAll(tracking: false).ToListAsync();
            return providers.Select(MapToResponse).ToList();
        }

        public async Task<AiProviderResponse> GetByIdAsync(Guid id)
        {
            var provider = await _aiProviderRepository.GetByIdAsync(id);
            if (provider is null)
                throw AppErrors.AiProviderNotFound;

            return MapToResponse(provider);
        }

        public async Task<AiProviderResponse> CreateAsync(CreateAiProviderRequest request)
        {
            var provider = new AiProvider
            {
                Id = Guid.NewGuid(),
                FirmDescription = request.FirmDescription,
                PhotoUrl = request.PhotoUrl,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _aiProviderRepository.AddAsync(provider);
            await _aiProviderRepository.SaveChangesAsync();

            return MapToResponse(provider);
        }

        public async Task UpdateAsync(Guid id, UpdateAiProviderRequest request)
        {
            var provider = await _aiProviderRepository.GetByIdAsync(id);
            if (provider is null)
                throw AppErrors.AiProviderNotFound;

            provider.FirmDescription = request.FirmDescription;
            provider.PhotoUrl = request.PhotoUrl;
            provider.IsBlocked = request.IsBlocked;
            provider.UpdatedDate = DateTime.UtcNow;

            _aiProviderRepository.Update(provider);
            await _aiProviderRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var provider = await _aiProviderRepository.GetByIdAsync(id);
            if (provider is null)
                throw AppErrors.AiProviderNotFound;

            _aiProviderRepository.Remove(provider);
            await _aiProviderRepository.SaveChangesAsync();
        }

        private static AiProviderResponse MapToResponse(AiProvider provider)
        {
            return new AiProviderResponse(
                provider.Id,
                provider.FirmDescription,
                provider.PhotoUrl,
                provider.IsBlocked,
                provider.CreatedDate,
                provider.UpdatedDate
            );
        }
    }
}
