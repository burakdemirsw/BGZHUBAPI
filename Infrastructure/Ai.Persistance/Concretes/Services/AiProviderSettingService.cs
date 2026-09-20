using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiProviderSetting;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// Sağlayıcı ayar tanımları ve değerleri. Değişiklikler AI chat'e IAiChatContextService önbelleği
    /// (AiChatProcessing:ConfigCacheSeconds) dolunca yansır.
    /// </summary>
    public class AiProviderSettingService : IAiProviderSettingService
    {
        private readonly IAiProviderRepository _aiProviderRepository;
        private readonly IAiProviderSettingDefinitionRepository _definitionRepository;
        private readonly IAiProviderSettingRepository _settingRepository;

        public AiProviderSettingService(
            IAiProviderRepository aiProviderRepository,
            IAiProviderSettingDefinitionRepository definitionRepository,
            IAiProviderSettingRepository settingRepository)
        {
            _aiProviderRepository = aiProviderRepository;
            _definitionRepository = definitionRepository;
            _settingRepository = settingRepository;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SETTING DEFINITIONS
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<List<AiProviderSettingDefinitionResponse>> GetDefinitionsAsync(Guid aiProviderId)
        {
            var definitions = await _definitionRepository
                .GetWhere(d => d.AiProviderId == aiProviderId, tracking: false)
                .OrderBy(d => d.SortOrder)
                .ThenBy(d => d.DisplayName)
                .ToListAsync();

            return definitions.Select(MapToDefinitionResponse).ToList();
        }

        /// <inheritdoc />
        public async Task<AiProviderSettingDefinitionResponse> CreateDefinitionAsync(CreateAiProviderSettingDefinitionRequest request)
        {
            var key = NormalizeKey(request.Key);

            var providerExists = await _aiProviderRepository
                .GetWhere(p => p.Id == request.AiProviderId, tracking: false)
                .AnyAsync();

            if (!providerExists)
                throw AppErrors.AiProviderNotFound;

            await EnsureDefinitionKeyIsUniqueAsync(request.AiProviderId, key, excludedDefinitionId: null);

            var definition = new AiProviderSettingDefinition
            {
                Id = Guid.NewGuid(),
                AiProviderId = request.AiProviderId,
                Key = key,
                DisplayName = request.DisplayName,
                InputType = request.InputType,
                IsRequired = request.IsRequired,
                Placeholder = request.Placeholder,
                DefaultValue = request.DefaultValue,
                SortOrder = request.SortOrder,
                IsActive = request.IsActive,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _definitionRepository.AddAsync(definition);
            await _definitionRepository.SaveChangesAsync();

            return MapToDefinitionResponse(definition);
        }

        /// <inheritdoc />
        public async Task UpdateDefinitionAsync(Guid id, UpdateAiProviderSettingDefinitionRequest request)
        {
            var definition = await _definitionRepository.GetByIdAsync(id)
                ?? throw AppErrors.AiProviderSettingDefinitionNotFound;

            var key = NormalizeKey(request.Key);
            await EnsureDefinitionKeyIsUniqueAsync(definition.AiProviderId, key, excludedDefinitionId: id);

            definition.Key = key;
            definition.DisplayName = request.DisplayName;
            definition.InputType = request.InputType;
            definition.IsRequired = request.IsRequired;
            definition.Placeholder = request.Placeholder;
            definition.DefaultValue = request.DefaultValue;
            definition.SortOrder = request.SortOrder;
            definition.IsActive = request.IsActive;
            definition.UpdatedDate = DateTime.UtcNow;

            _definitionRepository.Update(definition);
            await _definitionRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task DeleteDefinitionAsync(Guid id)
        {
            var definition = await _definitionRepository.GetByIdAsync(id)
                ?? throw AppErrors.AiProviderSettingDefinitionNotFound;

            // Bağlı AiProviderSettings kayıtları FK cascade ile silinir.
            _definitionRepository.Remove(definition);
            await _definitionRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SETTING VALUES
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<List<AiProviderSettingResponse>> GetByProviderIdAsync(Guid aiProviderId)
        {
            var settings = await _settingRepository
                .GetWhere(s => s.AiProviderId == aiProviderId, tracking: false)
                .Include(s => s.AiProviderSettingDefinition)
                .OrderBy(s => s.AiProviderSettingDefinition.SortOrder)
                .ThenBy(s => s.AiProviderSettingDefinition.DisplayName)
                .ToListAsync();

            return settings.Select(s => MapToResponse(s, s.AiProviderSettingDefinition)).ToList();
        }

        /// <inheritdoc />
        public async Task<AiProviderSettingResponse> GetByIdAsync(Guid id)
        {
            var setting = await _settingRepository
                .GetWhere(s => s.Id == id, tracking: false)
                .Include(s => s.AiProviderSettingDefinition)
                .FirstOrDefaultAsync()
                ?? throw AppErrors.AiProviderSettingNotFound;

            return MapToResponse(setting, setting.AiProviderSettingDefinition);
        }

        /// <inheritdoc />
        public async Task<AiProviderSettingResponse> CreateAsync(CreateAiProviderSettingRequest request)
        {
            var definition = await _definitionRepository.GetByIdAsync(request.AiProviderSettingDefinitionId)
                ?? throw AppErrors.AiProviderSettingDefinitionNotFound;

            if (definition.AiProviderId != request.AiProviderId)
                throw AppErrors.AiSettingDefinitionOwnerMismatch;

            var exists = await _settingRepository
                .GetWhere(s => s.AiProviderId == request.AiProviderId && s.AiProviderSettingDefinitionId == definition.Id, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.AiProviderSettingAlreadyExists;

            var setting = new AiProviderSetting
            {
                Id = Guid.NewGuid(),
                AiProviderId = request.AiProviderId,
                AiProviderSettingDefinitionId = definition.Id,
                Value = request.Value?.Trim() ?? string.Empty,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _settingRepository.AddAsync(setting);
            await _settingRepository.SaveChangesAsync();

            return MapToResponse(setting, definition);
        }

        /// <inheritdoc />
        public async Task UpdateAsync(Guid id, UpdateAiProviderSettingRequest request)
        {
            var setting = await _settingRepository.GetByIdAsync(id)
                ?? throw AppErrors.AiProviderSettingNotFound;

            setting.Value = request.Value?.Trim() ?? string.Empty;
            setting.UpdatedDate = DateTime.UtcNow;

            _settingRepository.Update(setting);
            await _settingRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id)
        {
            var setting = await _settingRepository.GetByIdAsync(id)
                ?? throw AppErrors.AiProviderSettingNotFound;

            _settingRepository.Remove(setting);
            await _settingRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // HELPERS
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task EnsureDefinitionKeyIsUniqueAsync(Guid aiProviderId, string key, Guid? excludedDefinitionId)
        {
            var exists = await _definitionRepository
                .GetWhere(d => d.AiProviderId == aiProviderId && d.Key == key && d.Id != excludedDefinitionId, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.AiProviderSettingDefinitionKeyAlreadyExists;
        }

        private static string NormalizeKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw AppErrors.AiSettingKeyRequired;

            return key.Trim();
        }

        private static AiProviderSettingDefinitionResponse MapToDefinitionResponse(AiProviderSettingDefinition definition)
        {
            return new AiProviderSettingDefinitionResponse(
                definition.Id,
                definition.AiProviderId,
                definition.Key,
                definition.DisplayName,
                definition.InputType,
                definition.IsRequired,
                definition.Placeholder,
                definition.DefaultValue,
                definition.SortOrder,
                definition.IsActive,
                definition.CreatedDate,
                definition.UpdatedDate);
        }

        private static AiProviderSettingResponse MapToResponse(AiProviderSetting setting, AiProviderSettingDefinition definition)
        {
            return new AiProviderSettingResponse(
                setting.Id,
                setting.AiProviderId,
                setting.AiProviderSettingDefinitionId,
                definition.Key,
                definition.DisplayName,
                definition.InputType,
                setting.Value,
                setting.CreatedDate,
                setting.UpdatedDate);
        }
    }
}
