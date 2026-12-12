using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Soru-cevap AI'ının modelini çözer: önce pazaryerinin ortak eşleştirmesi (dbo.MarketplaceQuestionAiModelMappings,
/// istisna olarak kalır), eşleştirme yoksa uygulamanın AI Ayarları'ndaki model (dbo.AiAppModelSettings: şirketin seçimi →
/// genel varsayılan → ilk aktif sağlayıcı). Eşleştirme var ama sağlayıcı / modeli pasifse uygulama modeline düşülmez,
/// hata verilir (yönetici eşleştirmeyi düzeltmeli).
/// </summary>
public sealed class MarketplaceQuestionAiModelResolver(
    IMarketplaceQuestionAiModelMappingRepository mappingRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    IAiChatContextService aiContextService,
    IAiAppModelService appModelService) : IMarketplaceQuestionAiModelResolver
{
    private const string NotMappedHint = "uygulama yöneticisine başvurun.";

    /// <inheritdoc />
    public async Task<MarketplaceQuestionAiModelSelection> ResolveAsync(Guid companyId, Guid? companyExtensionId = null, CancellationToken cancellationToken = default)
    {
        // Pazaryeri verilmediyse (bilgi kaynağı önerisi) şirketin modeli eşleştirilmiş ilk aktif pazaryeri.
        var channels = companyExtensionRepository.GetWhere(ce => ce.CompanyId == companyId, tracking: false);
        channels = companyExtensionId is { } channelId
            ? channels.Where(ce => ce.Id == channelId)
            : channels.Where(ce => ce.IsEnabled);

        var mapping = await channels
            .Join(mappingRepository.GetAll(tracking: false), ce => ce.ExtensionId, m => m.ExtensionId,
                (ce, m) => new { m.AiProviderId, m.AiModelId, ce.Extension.Name })
            .OrderBy(x => x.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (mapping is null)
        {
            var appModel = await appModelService.ResolveAsync(KnowledgeBaseApps.MarketplaceQuestions, companyId, cancellationToken)
                ?? throw AppErrors.MarketplaceQuestionAiModelNotFound($"kullanılabilir AI modeli yok; {NotMappedHint}");
            return new MarketplaceQuestionAiModelSelection(appModel.AiProviderId, appModel.ProviderName, appModel.ModelCodes, null);
        }

        var providers = await aiContextService.GetActiveProvidersAsync(cancellationToken);
        return await FromProviderAsync(providers, mapping.AiProviderId, mapping.AiModelId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionAiModelSelection> ResolveExplicitAsync(Guid providerId, Guid? modelId, CancellationToken cancellationToken = default)
    {
        var providers = await aiContextService.GetActiveProvidersAsync(cancellationToken);
        return await FromProviderAsync(providers, providerId, modelId, cancellationToken);
    }

    /// <summary>Seçili sağlayıcı (ve verildiyse modeli) aktif olmalı; model yoksa sağlayıcının modelleri öncelik sırasıyla.</summary>
    private async Task<MarketplaceQuestionAiModelSelection> FromProviderAsync(
        IReadOnlyList<AiChatProviderInfo> providers, Guid providerId, Guid? modelId, CancellationToken cancellationToken)
    {
        var provider = providers.FirstOrDefault(p => p.Id == providerId)
            ?? throw AppErrors.MarketplaceQuestionAiModelNotFound($"pazaryerine tanımlı sağlayıcı artık aktif değil; {NotMappedHint}");

        if (modelId is { } id)
        {
            var models = await aiContextService.GetModelsAsync(providerId, cancellationToken);
            var model = models.FirstOrDefault(m => m.Id == id)
                ?? throw AppErrors.MarketplaceQuestionAiModelNotFound($"pazaryerine tanımlı model artık aktif değil; {NotMappedHint}");
            return new MarketplaceQuestionAiModelSelection(provider.Id, provider.Name, [model.ModelCode], null);
        }

        var providerModels = await aiContextService.GetOrderedModelCodesAsync(providerId, null, cancellationToken);
        if (providerModels.Count == 0)
            throw AppErrors.MarketplaceQuestionAiModelNotFound($"tanımlı sağlayıcıda aktif model yok; {NotMappedHint}");
        return new MarketplaceQuestionAiModelSelection(provider.Id, provider.Name, providerModels, null);
    }
}
