using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.AiProvider;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services
{
    public class AiProviderService : IAiProviderService
    {
        private readonly IAiProviderRepository _aiProviderRepository;

        public AiProviderService(IAiProviderRepository aiProviderRepository)
        {
            _aiProviderRepository = aiProviderRepository;
        }

        public async Task<PagedResult<AiProviderResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _aiProviderRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(p => p.FirmDescription.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "firmdescription" => request.SortDescending ? query.OrderByDescending(p => p.FirmDescription) : query.OrderBy(p => p.FirmDescription),
                "createddate" => request.SortDescending ? query.OrderByDescending(p => p.CreatedDate) : query.OrderBy(p => p.CreatedDate),
                _ => query.OrderBy(p => p.FirmDescription)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(p => MapToResponse(p))
                .ToListAsync();

            return PagedResult<AiProviderResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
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
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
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
            provider.UpdatedDate = DateTime.Now;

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
