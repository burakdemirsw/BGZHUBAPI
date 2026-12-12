using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Company;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services
{
    /// <summary>
    /// AI Sohbet'in "Neler yapabilirim?" listesi (dbo.ExtensionChatFeatures + ExtensionDefinitions.ChatSummary / ChatNote).
    /// Liste bütün şirketlerde ortaktır; AI'a verilmez, yalnız sohbet ekranında gösterilir.
    /// </summary>
    public class ExtensionChatFeatureService : IExtensionChatFeatureService
    {
        private const int TitleMaxLength = 200;
        private const int ExamplePromptMaxLength = 500;
        private const int SummaryMaxLength = 300;
        private const int NoteMaxLength = 500;
        private const int MaxSortOrder = 99999;
        // Sıra verilmezse yeni özellik sona eklenir; aralık, arasına sonradan özellik eklenebilsin diye bırakılır.
        private const int SortOrderStep = 10;

        private readonly IExtensionChatFeatureRepository _featureRepository;
        private readonly IExtensionDefinitionRepository _definitionRepository;

        public ExtensionChatFeatureService(
            IExtensionChatFeatureRepository featureRepository,
            IExtensionDefinitionRepository definitionRepository)
        {
            _featureRepository = featureRepository;
            _definitionRepository = definitionRepository;
        }

        public async Task<List<ExtensionChatCapabilitiesResponse>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            var definitions = await _definitionRepository
                .GetAll(tracking: false)
                .Include(x => x.Category)
                .Include(x => x.ChatFeatures)
                .OrderBy(x => x.Name)
                .ToListAsync(cancellationToken);

            return definitions.Select(MapToCapabilities).ToList();
        }

        public async Task<ExtensionChatFeatureResponse> CreateAsync(CreateExtensionChatFeatureRequest request, CancellationToken cancellationToken = default)
        {
            await EnsureExtensionExistsAsync(request.ExtensionId, cancellationToken);
            var title = NormalizeRequired(request.Title, TitleMaxLength, "Özellik adı");
            var examplePrompt = NormalizeRequired(request.ExamplePrompt, ExamplePromptMaxLength, "Örnek soru");
            await EnsureTitleIsUniqueAsync(request.ExtensionId, title, excludeId: null, cancellationToken);

            var sortOrder = request.SortOrder is { } requested
                ? ValidateSortOrder(requested)
                : await GetNextSortOrderAsync(request.ExtensionId, cancellationToken);

            var now = DateTime.Now;
            var entity = new ExtensionChatFeature
            {
                Id = Guid.NewGuid(),
                ExtensionId = request.ExtensionId,
                Title = title,
                ExamplePrompt = examplePrompt,
                IsAction = request.IsAction,
                SortOrder = sortOrder,
                IsActive = request.IsActive,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _featureRepository.AddAsync(entity);
            await _featureRepository.SaveChangesAsync();
            return MapToResponse(entity);
        }

        public async Task<ExtensionChatFeatureResponse> UpdateAsync(UpdateExtensionChatFeatureRequest request, CancellationToken cancellationToken = default)
        {
            var entity = await _featureRepository.GetByIdAsync(request.Id)
                ?? throw AppErrors.ExtensionChatFeatureNotFound;

            await EnsureExtensionExistsAsync(request.ExtensionId, cancellationToken);
            var title = NormalizeRequired(request.Title, TitleMaxLength, "Özellik adı");
            var examplePrompt = NormalizeRequired(request.ExamplePrompt, ExamplePromptMaxLength, "Örnek soru");
            await EnsureTitleIsUniqueAsync(request.ExtensionId, title, request.Id, cancellationToken);

            entity.ExtensionId = request.ExtensionId;
            entity.Title = title;
            entity.ExamplePrompt = examplePrompt;
            entity.IsAction = request.IsAction;
            entity.SortOrder = ValidateSortOrder(request.SortOrder);
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.Now;

            _featureRepository.Update(entity);
            await _featureRepository.SaveChangesAsync();
            return MapToResponse(entity);
        }

        public async Task DeleteAsync(ExtensionChatFeatureIdRequest request, CancellationToken cancellationToken = default)
        {
            var entity = await _featureRepository.GetByIdAsync(request.Id)
                ?? throw AppErrors.ExtensionChatFeatureNotFound;

            _featureRepository.Remove(entity);
            await _featureRepository.SaveChangesAsync();
        }

        public async Task<ExtensionChatCapabilitiesResponse> UpdateSummaryAsync(UpdateExtensionChatSummaryRequest request, CancellationToken cancellationToken = default)
        {
            var definition = await _definitionRepository.GetByIdAsync(request.ExtensionId)
                ?? throw AppErrors.ExtensionDefinitionNotFound;

            definition.ChatSummary = NormalizeOptional(request.ChatSummary, SummaryMaxLength, "Özet");
            definition.ChatNote = NormalizeOptional(request.ChatNote, NoteMaxLength, "Not");
            definition.UpdatedDate = DateTime.Now;

            _definitionRepository.Update(definition);
            await _definitionRepository.SaveChangesAsync();

            var updated = await _definitionRepository
                .GetWhere(x => x.Id == request.ExtensionId, tracking: false)
                .Include(x => x.Category)
                .Include(x => x.ChatFeatures)
                .FirstAsync(cancellationToken);
            return MapToCapabilities(updated);
        }

        private async Task EnsureExtensionExistsAsync(Guid extensionId, CancellationToken cancellationToken)
        {
            var exists = await _definitionRepository
                .GetWhere(x => x.Id == extensionId, tracking: false)
                .AnyAsync(cancellationToken);
            if (!exists)
                throw AppErrors.ExtensionDefinitionNotFound;
        }

        private async Task EnsureTitleIsUniqueAsync(Guid extensionId, string title, Guid? excludeId, CancellationToken cancellationToken)
        {
            var exists = await _featureRepository
                .GetWhere(x => x.ExtensionId == extensionId && x.Title == title && (excludeId == null || x.Id != excludeId), tracking: false)
                .AnyAsync(cancellationToken);
            if (exists)
                throw AppErrors.ExtensionChatFeatureTitleAlreadyExists;
        }

        private async Task<int> GetNextSortOrderAsync(Guid extensionId, CancellationToken cancellationToken)
        {
            var max = await _featureRepository
                .GetWhere(x => x.ExtensionId == extensionId, tracking: false)
                .MaxAsync(x => (int?)x.SortOrder, cancellationToken) ?? 0;
            return Math.Min(max + SortOrderStep, MaxSortOrder);
        }

        private static int ValidateSortOrder(int sortOrder)
        {
            if (sortOrder < 0 || sortOrder > MaxSortOrder)
                throw AppErrors.ExtensionChatFeatureInvalidRequest($"Sıra 0 ile {MaxSortOrder} arasında olmalı.");
            return sortOrder;
        }

        private static string NormalizeRequired(string? value, int maxLength, string fieldName)
        {
            var trimmed = value?.Trim() ?? string.Empty;
            if (trimmed.Length == 0)
                throw AppErrors.ExtensionChatFeatureInvalidRequest($"{fieldName} zorunludur.");
            if (trimmed.Length > maxLength)
                throw AppErrors.ExtensionChatFeatureInvalidRequest($"{fieldName} en fazla {maxLength} karakter olabilir.");
            return trimmed;
        }

        private static string? NormalizeOptional(string? value, int maxLength, string fieldName)
        {
            var trimmed = value?.Trim();
            if (string.IsNullOrEmpty(trimmed))
                return null;
            if (trimmed.Length > maxLength)
                throw AppErrors.ExtensionChatFeatureInvalidRequest($"{fieldName} en fazla {maxLength} karakter olabilir.");
            return trimmed;
        }

        private static ExtensionChatCapabilitiesResponse MapToCapabilities(ExtensionDefinition definition)
        {
            return new ExtensionChatCapabilitiesResponse(
                definition.Id,
                definition.Code,
                definition.Name,
                definition.CategoryCode,
                definition.Category?.Name,
                definition.Mention,
                definition.PhotoUrl,
                definition.IsActive,
                definition.ChatSummary,
                definition.ChatNote,
                definition.ChatFeatures
                    .OrderBy(x => x.SortOrder)
                    .ThenBy(x => x.Title)
                    .Select(MapToResponse)
                    .ToList());
        }

        private static ExtensionChatFeatureResponse MapToResponse(ExtensionChatFeature entity)
        {
            return new ExtensionChatFeatureResponse(
                entity.Id,
                entity.ExtensionId,
                entity.Title,
                entity.ExamplePrompt,
                entity.IsAction,
                entity.SortOrder,
                entity.IsActive,
                entity.CreatedDate,
                entity.UpdatedDate);
        }
    }
}
