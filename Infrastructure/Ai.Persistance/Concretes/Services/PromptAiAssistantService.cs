using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.PromptAiAssistant;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services
{
    public class PromptAiAssistantService : IPromptAiAssistantService
    {
        private readonly IPromptAiAssistantRepository _promptAiAssistantRepository;

        public PromptAiAssistantService(IPromptAiAssistantRepository promptAiAssistantRepository)
        {
            _promptAiAssistantRepository = promptAiAssistantRepository;
        }

        public async Task<PagedResult<PromptAiAssistantResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _promptAiAssistantRepository.GetAll(tracking: false).AsQueryable();

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "order" => request.SortDescending ? query.OrderByDescending(pa => pa.Order) : query.OrderBy(pa => pa.Order),
                "createddate" => request.SortDescending ? query.OrderByDescending(pa => pa.CreatedDate) : query.OrderBy(pa => pa.CreatedDate),
                _ => query.OrderBy(pa => pa.Order)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(pa => MapToResponse(pa))
                .ToListAsync();

            return PagedResult<PromptAiAssistantResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<PromptAiAssistantResponse> GetByIdAsync(Guid id)
        {
            var promptAiAssistant = await _promptAiAssistantRepository.GetByIdAsync(id);
            if (promptAiAssistant is null)
                throw AppErrors.PromptAiAssistantNotFound;

            return MapToResponse(promptAiAssistant);
        }

        public async Task<List<PromptAiAssistantResponse>> GetByPromptIdAsync(Guid promptId)
        {
            var items = await _promptAiAssistantRepository
                .GetWhere(pa => pa.PromptId == promptId, tracking: false)
                .OrderBy(pa => pa.Order)
                .ToListAsync();
            return items.Select(pa => MapToResponse(pa)).ToList();
        }

        public async Task<List<PromptAiAssistantResponse>> GetByAiAssistantIdAsync(Guid aiAssistantId)
        {
            var items = await _promptAiAssistantRepository
                .GetWhere(pa => pa.AiAssistantId == aiAssistantId, tracking: false)
                .OrderBy(pa => pa.Order)
                .ToListAsync();
            return items.Select(pa => MapToResponse(pa)).ToList();
        }

        public async Task<PromptAiAssistantResponse> CreateAsync(CreatePromptAiAssistantRequest request)
        {
            var promptAiAssistant = new PromptAiAssistant
            {
                Id = Guid.NewGuid(),
                PromptId = request.PromptId,
                AiAssistantId = request.AiAssistantId,
                Order = request.Order,
                IsFirst = request.IsFirst,
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _promptAiAssistantRepository.AddAsync(promptAiAssistant);
            await _promptAiAssistantRepository.SaveChangesAsync();

            return MapToResponse(promptAiAssistant);
        }

        public async Task UpdateAsync(Guid id, UpdatePromptAiAssistantRequest request)
        {
            var promptAiAssistant = await _promptAiAssistantRepository.GetByIdAsync(id);
            if (promptAiAssistant is null)
                throw AppErrors.PromptAiAssistantNotFound;

            promptAiAssistant.PromptId = request.PromptId;
            promptAiAssistant.AiAssistantId = request.AiAssistantId;
            promptAiAssistant.Order = request.Order;
            promptAiAssistant.IsFirst = request.IsFirst;
            promptAiAssistant.UserId = request.UserId;
            promptAiAssistant.CompanyId = request.CompanyId;
            promptAiAssistant.UpdatedDate = DateTime.Now;

            _promptAiAssistantRepository.Update(promptAiAssistant);
            await _promptAiAssistantRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var promptAiAssistant = await _promptAiAssistantRepository.GetByIdAsync(id);
            if (promptAiAssistant is null)
                throw AppErrors.PromptAiAssistantNotFound;

            _promptAiAssistantRepository.Remove(promptAiAssistant);
            await _promptAiAssistantRepository.SaveChangesAsync();
        }

        private static PromptAiAssistantResponse MapToResponse(PromptAiAssistant pa)
        {
            return new PromptAiAssistantResponse(
                pa.Id, pa.PromptId, pa.AiAssistantId, pa.Order, pa.IsFirst,
                pa.UserId, pa.CompanyId, pa.CreatedDate, pa.UpdatedDate);
        }
    }
}
