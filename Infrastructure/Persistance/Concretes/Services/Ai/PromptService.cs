using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Prompt;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class PromptService : IPromptService
    {
        private readonly IPromptRepository _promptRepository;

        public PromptService(IPromptRepository promptRepository)
        {
            _promptRepository = promptRepository;
        }

        public async Task<PagedResult<PromptResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _promptRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(p => p.PromptText.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "order" => request.SortDescending ? query.OrderByDescending(p => p.Order) : query.OrderBy(p => p.Order),
                "createddate" => request.SortDescending ? query.OrderByDescending(p => p.CreatedDate) : query.OrderBy(p => p.CreatedDate),
                _ => query.OrderByDescending(p => p.CreatedDate)
            };

            var items = await query
                .Include(p => p.Integration)
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(p => MapToResponse(p))
                .ToListAsync();

            return PagedResult<PromptResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<PromptResponse> GetByIdAsync(Guid id)
        {
            var prompt = await _promptRepository
                .GetWhere(p => p.Id == id, tracking: false)
                .Include(p => p.Integration)
                .FirstOrDefaultAsync();

            if (prompt is null)
                throw AppErrors.PromptNotFound;

            return MapToResponse(prompt);
        }

        public async Task<PromptResponse> CreateAsync(CreatePromptRequest request)
        {
            var prompt = new Prompt
            {
                Id = Guid.NewGuid(),
                PromtTypeId = request.PromtTypeId,
                PromptText = request.PromptText,
                ShortDescription = request.ShortDescription,
                Order = request.Order,
                IsFirst = request.IsFirst,
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                IntegrationId = request.IntegrationId,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _promptRepository.AddAsync(prompt);
            await _promptRepository.SaveChangesAsync();

            return MapToResponse(prompt);
        }

        public async Task UpdateAsync(Guid id, UpdatePromptRequest request)
        {
            var prompt = await _promptRepository.GetByIdAsync(id);
            if (prompt is null)
                throw AppErrors.PromptNotFound;

            prompt.PromtTypeId = request.PromtTypeId;
            prompt.PromptText = request.PromptText;
            prompt.ShortDescription = request.ShortDescription;
            prompt.Order = request.Order;
            prompt.IsFirst = request.IsFirst;
            prompt.UserId = request.UserId;
            prompt.CompanyId = request.CompanyId;
            prompt.IntegrationId = request.IntegrationId;
            prompt.UpdatedDate = DateTime.Now;

            _promptRepository.Update(prompt);
            await _promptRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var prompt = await _promptRepository.GetByIdAsync(id);
            if (prompt is null)
                throw AppErrors.PromptNotFound;

            _promptRepository.Remove(prompt);
            await _promptRepository.SaveChangesAsync();
        }

        private static PromptResponse MapToResponse(Prompt p)
        {
            return new PromptResponse(
                p.Id,
                p.PromtTypeId,
                p.PromptText,
                p.ShortDescription,
                p.Order,
                p.IsFirst,
                p.UserId,
                p.CompanyId,
                p.IntegrationId,
                p.Integration?.IntegrationDescription,
                p.CreatedDate,
                p.UpdatedDate);
        }
    }
}
