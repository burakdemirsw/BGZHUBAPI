using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.AiModel;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class AiModelService : IAiModelService
    {
        private readonly IAiModelRepository _aiModelRepository;

        public AiModelService(IAiModelRepository aiModelRepository)
        {
            _aiModelRepository = aiModelRepository;
        }

        public async Task<PagedResult<AiModelResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _aiModelRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(m =>
                    m.ModelCode.ToLower().Contains(searchTerm) ||
                    m.Name.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "priorityorder" => request.SortDescending ? query.OrderByDescending(m => m.PriorityOrder) : query.OrderBy(m => m.PriorityOrder),
                "name" => request.SortDescending ? query.OrderByDescending(m => m.Name) : query.OrderBy(m => m.Name),
                "modelcode" => request.SortDescending ? query.OrderByDescending(m => m.ModelCode) : query.OrderBy(m => m.ModelCode),
                "createddate" => request.SortDescending ? query.OrderByDescending(m => m.CreatedDate) : query.OrderBy(m => m.CreatedDate),
                _ => query.OrderBy(m => m.PriorityOrder).ThenBy(m => m.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(m => MapToResponse(m))
                .ToListAsync();

            return PagedResult<AiModelResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<AiModelResponse> GetByIdAsync(Guid id)
        {
            var model = await _aiModelRepository.GetByIdAsync(id);
            if (model is null)
                throw AppErrors.AiModelNotFound;

            return MapToResponse(model);
        }

        public async Task<List<AiModelResponse>> GetByProviderIdAsync(Guid providerId)
        {
            var models = await _aiModelRepository
                .GetWhere(m => m.AiProviderId == providerId, tracking: false)
                .OrderBy(m => m.PriorityOrder)
                .ThenBy(m => m.Name)
                .ToListAsync();
            return models.Select(MapToResponse).ToList();
        }

        public async Task<AiModelResponse> GetByModelCodeAsync(string modelCode)
        {
            var model = await _aiModelRepository
                .GetSingleAsync(m => m.ModelCode == modelCode, tracking: false);
            if (model is null)
                throw AppErrors.AiModelNotFound;

            return MapToResponse(model);
        }

        public async Task<AiModelResponse> CreateAsync(CreateAiModelRequest request)
        {
            var model = new AiModel
            {
                Id = Guid.NewGuid(),
                AiProviderId = request.AiProviderId,
                PriorityOrder = request.PriorityOrder,
                Name = request.Name,
                ModelCode = request.ModelCode,
                InputTokenLimit = request.InputTokenLimit,
                OutputTokenLimit = request.OutputTokenLimit,
                ContextWindow = request.ContextWindow,
                InputPrice = request.InputPrice,
                OutputPrice = request.OutputPrice,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _aiModelRepository.AddAsync(model);
            await _aiModelRepository.SaveChangesAsync();

            return MapToResponse(model);
        }

        public async Task UpdateAsync(Guid id, UpdateAiModelRequest request)
        {
            var model = await _aiModelRepository.GetByIdAsync(id);
            if (model is null)
                throw AppErrors.AiModelNotFound;

            model.AiProviderId = request.AiProviderId;
            model.PriorityOrder = request.PriorityOrder;
            model.Name = request.Name;
            model.ModelCode = request.ModelCode;
            model.InputTokenLimit = request.InputTokenLimit;
            model.OutputTokenLimit = request.OutputTokenLimit;
            model.ContextWindow = request.ContextWindow;
            model.InputPrice = request.InputPrice;
            model.OutputPrice = request.OutputPrice;
            model.IsBlocked = request.IsBlocked;
            model.UpdatedDate = DateTime.Now;

            _aiModelRepository.Update(model);
            await _aiModelRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var model = await _aiModelRepository.GetByIdAsync(id);
            if (model is null)
                throw AppErrors.AiModelNotFound;

            _aiModelRepository.Remove(model);
            await _aiModelRepository.SaveChangesAsync();
        }

        private static AiModelResponse MapToResponse(AiModel model)
        {
            return new AiModelResponse(
                model.Id,
                model.AiProviderId,
                model.PriorityOrder,
                model.Name,
                model.ModelCode,
                model.InputTokenLimit,
                model.OutputTokenLimit,
                model.ContextWindow,
                model.InputPrice,
                model.OutputPrice,
                model.IsBlocked,
                model.CreatedDate,
                model.UpdatedDate
            );
        }
    }
}
