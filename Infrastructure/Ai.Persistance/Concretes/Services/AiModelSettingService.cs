using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiModelSetting;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// Model ayar tanımları ve değerleri. Değişiklikler AI chat'e IAiChatContextService önbelleği
    /// (AiChatProcessing:ConfigCacheSeconds) dolunca yansır.
    /// </summary>
    public class AiModelSettingService : IAiModelSettingService
    {
        private readonly IAiModelRepository _aiModelRepository;
        private readonly IAiModelSettingDefinitionRepository _definitionRepository;
        private readonly IAiModelSettingRepository _settingRepository;

        public AiModelSettingService(
            IAiModelRepository aiModelRepository,
            IAiModelSettingDefinitionRepository definitionRepository,
            IAiModelSettingRepository settingRepository)
        {
            _aiModelRepository = aiModelRepository;
            _definitionRepository = definitionRepository;
            _settingRepository = settingRepository;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SETTING DEFINITIONS
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<List<AiModelSettingDefinitionResponse>> GetDefinitionsAsync(Guid aiModelId)
        {
            var definitions = await _definitionRepository
                .GetWhere(d => d.AiModelId == aiModelId, tracking: false)
                .OrderBy(d => d.SortOrder)
                .ThenBy(d => d.DisplayName)
                .ToListAsync();

            return definitions.Select(MapToDefinitionResponse).ToList();
        }

        /// <inheritdoc />
        public async Task<AiModelSettingDefinitionResponse> CreateDefinitionAsync(CreateAiModelSettingDefinitionRequest request)
        {
            var key = NormalizeKey(request.Key);

            var modelExists = await _aiModelRepository
                .GetWhere(m => m.Id == request.AiModelId, tracking: false)
                .AnyAsync();

            if (!modelExists)
                throw AppErrors.AiModelNotFound;

            await EnsureDefinitionKeyIsUniqueAsync(request.AiModelId, key, excludedDefinitionId: null);

            var definition = new AiModelSettingDefinition
            {
                Id = Guid.NewGuid(),
                AiModelId = request.AiModelId,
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
        public async Task UpdateDefinitionAsync(Guid id, UpdateAiModelSettingDefinitionRequest request)
        {
            var definition = await _definitionRepository.GetByIdAsync(id)
                ?? throw AppErrors.AiModelSettingDefinitionNotFound;

            var key = NormalizeKey(request.Key);
            await EnsureDefinitionKeyIsUniqueAsync(definition.AiModelId, key, excludedDefinitionId: id);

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
                ?? throw AppErrors.AiModelSettingDefinitionNotFound;

            // Bağlı AiModelSettings kayıtları FK cascade ile silinir.
            _definitionRepository.Remove(definition);
            await _definitionRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // SETTING VALUES
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<List<AiModelSettingResponse>> GetByModelIdAsync(Guid aiModelId)
        {
            var settings = await _settingRepository
                .GetWhere(s => s.AiModelId == aiModelId, tracking: false)
                .Include(s => s.AiModelSettingDefinition)
                .OrderBy(s => s.AiModelSettingDefinition.SortOrder)
                .ThenBy(s => s.AiModelSettingDefinition.DisplayName)
                .ToListAsync();

            return settings.Select(s => MapToResponse(s, s.AiModelSettingDefinition)).ToList();
        }

        /// <inheritdoc />
        public async Task<AiModelSettingResponse> GetByIdAsync(Guid id)
        {
            var setting = await _settingRepository
                .GetWhere(s => s.Id == id, tracking: false)
                .Include(s => s.AiModelSettingDefinition)
                .FirstOrDefaultAsync()
                ?? throw AppErrors.AiModelSettingNotFound;

            return MapToResponse(setting, setting.AiModelSettingDefinition);
        }

        /// <inheritdoc />
        public async Task<AiModelSettingResponse> CreateAsync(CreateAiModelSettingRequest request)
        {
            var definition = await _definitionRepository.GetByIdAsync(request.AiModelSettingDefinitionId)
                ?? throw AppErrors.AiModelSettingDefinitionNotFound;

            if (definition.AiModelId != request.AiModelId)
                throw AppErrors.AiSettingDefinitionOwnerMismatch;

            var exists = await _settingRepository
                .GetWhere(s => s.AiModelId == request.AiModelId && s.AiModelSettingDefinitionId == definition.Id, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.AiModelSettingAlreadyExists;

            var setting = new AiModelSetting
            {
                Id = Guid.NewGuid(),
                AiModelId = request.AiModelId,
                AiModelSettingDefinitionId = definition.Id,
                Value = request.Value?.Trim() ?? string.Empty,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _settingRepository.AddAsync(setting);
            await _settingRepository.SaveChangesAsync();

            return MapToResponse(setting, definition);
        }

        /// <inheritdoc />
        public async Task UpdateAsync(Guid id, UpdateAiModelSettingRequest request)
        {
            var setting = await _settingRepository.GetByIdAsync(id)
                ?? throw AppErrors.AiModelSettingNotFound;

            setting.Value = request.Value?.Trim() ?? string.Empty;
            setting.UpdatedDate = DateTime.UtcNow;

            _settingRepository.Update(setting);
            await _settingRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id)
        {
            var setting = await _settingRepository.GetByIdAsync(id)
                ?? throw AppErrors.AiModelSettingNotFound;

            _settingRepository.Remove(setting);
            await _settingRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // HELPERS
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task EnsureDefinitionKeyIsUniqueAsync(Guid aiModelId, string key, Guid? excludedDefinitionId)
        {
            var exists = await _definitionRepository
                .GetWhere(d => d.AiModelId == aiModelId && d.Key == key && d.Id != excludedDefinitionId, tracking: false)
                .AnyAsync();

            if (exists)
                throw AppErrors.AiModelSettingDefinitionKeyAlreadyExists;
        }

        private static string NormalizeKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw AppErrors.AiSettingKeyRequired;

            return key.Trim();
        }

        private static AiModelSettingDefinitionResponse MapToDefinitionResponse(AiModelSettingDefinition definition)
        {
            return new AiModelSettingDefinitionResponse(
                definition.Id,
                definition.AiModelId,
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

        private static AiModelSettingResponse MapToResponse(AiModelSetting setting, AiModelSettingDefinition definition)
        {
            return new AiModelSettingResponse(
                setting.Id,
                setting.AiModelId,
                setting.AiModelSettingDefinitionId,
                definition.Key,
                definition.DisplayName,
                definition.InputType,
                setting.Value,
                setting.CreatedDate,
                setting.UpdatedDate);
        }
    }
}
