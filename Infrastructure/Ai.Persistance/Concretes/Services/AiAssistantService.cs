using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.AiAssistant;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services
{
    public class AiAssistantService : IAiAssistantService
    {
        private readonly IAiAssistantRepository _aiAssistantRepository;

        public AiAssistantService(IAiAssistantRepository aiAssistantRepository)
        {
            _aiAssistantRepository = aiAssistantRepository;
        }

        public async Task<PagedResult<AiAssistantResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _aiAssistantRepository
                .GetWhere(a => a.CompanyId == request.CompanyId, tracking: false);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(a => a.Name.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending ? query.OrderByDescending(a => a.Name) : query.OrderBy(a => a.Name),
                "createddate" => request.SortDescending ? query.OrderByDescending(a => a.CreatedDate) : query.OrderBy(a => a.CreatedDate),
                _ => query.OrderByDescending(a => a.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(a => MapToResponse(a))
                .ToListAsync();

            return PagedResult<AiAssistantResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<AiAssistantResponse> GetByIdAsync(Guid id)
        {
            var assistant = await _aiAssistantRepository.GetByIdAsync(id);
            if (assistant is null)
                throw AppErrors.AiAssistantNotFound;

            return MapToResponse(assistant);
        }

        public async Task<List<AiAssistantResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _aiAssistantRepository
                .GetWhere(a => a.UserId == userId, tracking: false)
                .OrderByDescending(a => a.CreatedDate)
                .ToListAsync();
            return items.Select(a => MapToResponse(a)).ToList();
        }

        public async Task<AiAssistantResponse> CreateAsync(CreateAiAssistantRequest request)
        {
            var assistant = new AiAssistant
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                Name = request.Name,
                Order = request.Order,
                AiProviderId = request.AiProviderId,
                AiModelId = request.AiModelId,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _aiAssistantRepository.AddAsync(assistant);
            await _aiAssistantRepository.SaveChangesAsync();

            return MapToResponse(assistant);
        }

        public async Task UpdateAsync(Guid id, UpdateAiAssistantRequest request)
        {
            var assistant = await _aiAssistantRepository.GetByIdAsync(id);
            if (assistant is null)
                throw AppErrors.AiAssistantNotFound;

            assistant.UserId = request.UserId;
            assistant.CompanyId = request.CompanyId;
            assistant.Name = request.Name;
            assistant.Order = request.Order;
            assistant.AiProviderId = request.AiProviderId;
            assistant.AiModelId = request.AiModelId;
            assistant.IsBlocked = request.IsBlocked;
            assistant.UpdatedDate = DateTime.Now;

            _aiAssistantRepository.Update(assistant);
            await _aiAssistantRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var assistant = await _aiAssistantRepository.GetByIdAsync(id);
            if (assistant is null)
                throw AppErrors.AiAssistantNotFound;

            _aiAssistantRepository.Remove(assistant);
            await _aiAssistantRepository.SaveChangesAsync();
        }

        public async Task<List<AiAssistantResponse>> GetByCompanyIdAsync(Guid companyId)
        {
            var items = await _aiAssistantRepository
                .GetWhere(a => a.CompanyId == companyId, tracking: false)
                .OrderByDescending(a => a.CreatedDate)
                .ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        private static AiAssistantResponse MapToResponse(AiAssistant a)
        {
            return new AiAssistantResponse(
                a.Id, a.UserId, a.CompanyId, a.Name, a.Order, a.AiProviderId,
                a.AiModelId, a.IsBlocked,
                a.CreatedDate, a.UpdatedDate);
        }
    }
}
