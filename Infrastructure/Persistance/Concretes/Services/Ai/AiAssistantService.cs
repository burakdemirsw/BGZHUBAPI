using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.AiAssistant;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class AiAssistantService : IAiAssistantService
    {
        private readonly IAiAssistantRepository _aiAssistantRepository;

        public AiAssistantService(IAiAssistantRepository aiAssistantRepository)
        {
            _aiAssistantRepository = aiAssistantRepository;
        }

        public async Task<List<AiAssistantResponse>> GetAllAsync()
        {
            var items = await _aiAssistantRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(a => MapToResponse(a)).ToList();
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
                Name = request.Name,
                AiProviderId = request.AiProviderId,
                AiModelId = request.AiModelId,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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
            assistant.Name = request.Name;
            assistant.AiProviderId = request.AiProviderId;
            assistant.AiModelId = request.AiModelId;
            assistant.IsBlocked = request.IsBlocked;
            assistant.UpdatedDate = DateTime.UtcNow;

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

        private static AiAssistantResponse MapToResponse(AiAssistant a)
        {
            return new AiAssistantResponse(
                a.Id, a.UserId, a.Name, a.AiProviderId,
                a.AiModelId, a.IsBlocked,
                a.CreatedDate, a.UpdatedDate);
        }
    }
}
