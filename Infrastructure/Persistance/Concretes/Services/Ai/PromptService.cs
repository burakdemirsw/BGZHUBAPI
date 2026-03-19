using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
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

        public async Task<List<PromptResponse>> GetAllAsync()
        {
            var items = await _promptRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(p => MapToResponse(p)).ToList();
        }

        public async Task<PromptResponse> GetByIdAsync(Guid id)
        {
            var prompt = await _promptRepository.GetByIdAsync(id);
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
                Order = request.Order,
                IsFirst = request.IsFirst,
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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
            prompt.Order = request.Order;
            prompt.IsFirst = request.IsFirst;
            prompt.UserId = request.UserId;
            prompt.CompanyId = request.CompanyId;
            prompt.UpdatedDate = DateTime.UtcNow;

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
                p.Order,
                p.IsFirst,
                p.UserId,
                p.CompanyId,
                p.CreatedDate,
                p.UpdatedDate);
        }
    }
}
