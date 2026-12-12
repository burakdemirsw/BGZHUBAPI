using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Pazaryeri başına Soru &amp; Cevap AI modeli (dbo.MarketplaceQuestionAiModelMappings); tüm şirketler için ortaktır.
/// Yetki controller'dadır (<c>[SystemAdminRequired]</c>).
/// </summary>
public sealed class MarketplaceQuestionAiModelMappingService(
    IMarketplaceQuestionAiModelMappingRepository mappingRepository,
    IMarketplaceQuestionAiChannelSettingRepository channelRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    IMarketplaceQuestionSyncService syncService,
    IAiChatContextService aiContextService) : IMarketplaceQuestionAiModelMappingService
{
    /// <inheritdoc />
    public async Task<List<MarketplaceQuestionAiModelMappingResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var providers = await syncService.GetProvidersAsync(null, cancellationToken);
        var extensionIds = providers.Select(p => p.ExtensionId).ToList();

        var mappings = await mappingRepository
            .GetWhere(m => extensionIds.Contains(m.ExtensionId), tracking: false)
            .ToDictionaryAsync(m => m.ExtensionId, cancellationToken);
        var companyCounts = await companyExtensionRepository
            .GetWhere(ce => extensionIds.Contains(ce.ExtensionId), tracking: false)
            .GroupBy(ce => ce.ExtensionId)
            .Select(g => new { g.Key, Count = g.Select(ce => ce.CompanyId).Distinct().Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
        var autoCounts = await channelRepository
            .GetWhere(c => c.IsAutoAnswerEnabled && extensionIds.Contains(c.CompanyExtension.ExtensionId), tracking: false)
            .GroupBy(c => c.CompanyExtension.ExtensionId)
            .Select(g => new { g.Key, Count = g.Select(c => c.CompanyId).Distinct().Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

        return providers
            .Select(p =>
            {
                mappings.TryGetValue(p.ExtensionId, out var m);
                return new MarketplaceQuestionAiModelMappingResponse(
                    p.ExtensionId, p.ProviderCode, p.ProviderName, p.ProviderPhotoUrl,
                    m?.AiProviderId, m?.AiModelId,
                    companyCounts.GetValueOrDefault(p.ExtensionId),
                    autoCounts.GetValueOrDefault(p.ExtensionId),
                    m?.UpdatedDate);
            })
            .ToList();
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionAiModelMappingResponse> SaveAsync(SaveMarketplaceQuestionAiModelMappingRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var providers = await syncService.GetProvidersAsync(null, cancellationToken);
        var provider = providers.FirstOrDefault(p => p.ExtensionId == request.ExtensionId)
            ?? throw AppErrors.MarketplaceQuestionInvalidRequest("Soru aktarımı desteklenen bir pazaryeri seçin.");
        await ValidateModelAsync(request.AiProviderId, request.AiModelId, cancellationToken);

        var entity = await mappingRepository
            .GetWhere(m => m.ExtensionId == request.ExtensionId)
            .FirstOrDefaultAsync(cancellationToken);
        var now = DateTime.UtcNow;

        if (request.AiProviderId is not { } aiProviderId)
        {
            // Eşleştirme kaldırılır; şirketlerin otomatik cevaplama ayarı korunur ama model yokken çalışmaz.
            if (entity is not null)
            {
                mappingRepository.Remove(entity);
                await mappingRepository.SaveChangesAsync();
            }
        }
        else
        {
            if (entity is null)
            {
                entity = new MarketplaceQuestionAiModelMapping { Id = Guid.NewGuid(), ExtensionId = request.ExtensionId, CreatedDate = now };
                await mappingRepository.AddAsync(entity);
            }

            entity.AiProviderId = aiProviderId;
            entity.AiModelId = request.AiModelId;
            entity.UpdatedDate = now;
            await mappingRepository.SaveChangesAsync();
        }

        return (await GetAllAsync(cancellationToken)).First(m => m.ExtensionId == provider.ExtensionId);
    }

    /// <summary>Sağlayıcı aktif olmalı; model verildiyse o sağlayıcının aktif modeli olmalı.</summary>
    private async Task ValidateModelAsync(Guid? providerId, Guid? modelId, CancellationToken cancellationToken)
    {
        if (providerId is null)
        {
            if (modelId is not null)
                throw AppErrors.MarketplaceQuestionInvalidRequest("Model seçmek için önce sağlayıcı seçin.");
            return;
        }

        var providers = await aiContextService.GetActiveProvidersAsync(cancellationToken);
        if (providers.All(p => p.Id != providerId))
            throw AppErrors.MarketplaceQuestionAiModelNotFound("seçilen sağlayıcı aktif değil.");

        if (modelId is null)
            return;

        var models = await aiContextService.GetModelsAsync(providerId.Value, cancellationToken);
        if (models.All(m => m.Id != modelId))
            throw AppErrors.MarketplaceQuestionAiModelNotFound("seçilen model bu sağlayıcıda aktif değil.");
    }
}
