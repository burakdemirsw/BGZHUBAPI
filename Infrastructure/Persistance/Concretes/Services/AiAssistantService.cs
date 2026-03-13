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

        public async Task<List<AiAssistantResponse>> GetActiveByUserIdAsync(Guid userId)
        {
            var items = await _aiAssistantRepository
                .GetWhere(a => a.UserId == userId && a.IsActive, tracking: false)
                .OrderByDescending(a => a.CreatedDate)
                .ToListAsync();
            return items.Select(a => MapToResponse(a)).ToList();
        }

        public async Task<AiAssistantResponse?> GetByUserIdAndSlugAsync(Guid userId, string slug)
        {
            var assistant = await _aiAssistantRepository
                .GetSingleAsync(a => a.UserId == userId && a.Slug == slug, tracking: false);

            return assistant is null ? null : MapToResponse(assistant);
        }

        public async Task<AiAssistantResponse> CreateAsync(CreateAiAssistantRequest request)
        {
            var assistant = new AiAssistant
            {
                Id = Guid.NewGuid(),
                IntegrationId = request.IntegrationId,
                UserId = request.UserId,
                Name = request.Name,
                Slug = request.Slug,
                Provider = request.Provider,
                Model = request.Model,
                SystemPrompt = request.SystemPrompt,
                Temperature = request.Temperature,
                TopP = request.TopP,
                MaxOutputTokens = request.MaxOutputTokens,
                Meta = request.Meta,
                IsActive = true,
                IsVisible = true,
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

            assistant.IntegrationId = request.IntegrationId;
            assistant.UserId = request.UserId;
            assistant.Name = request.Name;
            assistant.Slug = request.Slug;
            assistant.Provider = request.Provider;
            assistant.Model = request.Model;
            assistant.SystemPrompt = request.SystemPrompt;
            assistant.Temperature = request.Temperature;
            assistant.TopP = request.TopP;
            assistant.MaxOutputTokens = request.MaxOutputTokens;
            assistant.Meta = request.Meta;
            assistant.IsActive = request.IsActive;
            assistant.IsVisible = request.IsVisible;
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

        public async Task ToggleActiveAsync(Guid id)
        {
            var assistant = await _aiAssistantRepository.GetByIdAsync(id);
            if (assistant is null)
                throw AppErrors.AiAssistantNotFound;

            assistant.IsActive = !assistant.IsActive;
            assistant.UpdatedDate = DateTime.UtcNow;

            _aiAssistantRepository.Update(assistant);
            await _aiAssistantRepository.SaveChangesAsync();
        }

        private static AiAssistantResponse MapToResponse(AiAssistant a)
        {
            return new AiAssistantResponse(
                a.Id, a.IntegrationId, a.UserId, a.Name, a.Slug,
                a.Provider, a.Model, a.SystemPrompt, a.Temperature, a.TopP,
                a.MaxOutputTokens, a.Meta, a.IsActive, a.IsVisible, a.IsBlocked,
                a.CreatedDate, a.UpdatedDate);
        }
    }
}
