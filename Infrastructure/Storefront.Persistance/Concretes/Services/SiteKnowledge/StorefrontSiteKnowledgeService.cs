using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.SiteKnowledge;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.SiteKnowledge;

/// <inheritdoc />
public sealed class StorefrontSiteKnowledgeService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontSiteReader siteReader,
    IKnowledgeBaseService knowledgeBaseService,
    IAiAppModelService appModelService,
    IOpenAiClientService openAiClient,
    IAiCreditService aiCreditService,
    ILogger<StorefrontSiteKnowledgeService> logger) : IStorefrontSiteKnowledgeService
{
    /// <inheritdoc />
    public async Task<SuggestStorefrontSiteKnowledgeResponse> SuggestAsync(Guid userId, SuggestStorefrontSiteKnowledgeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
        var address = StorefrontSiteAddress.Parse(request.Url) ?? throw StorefrontErrors.KnowledgeSiteAddressInvalid;

        // Site yarım dakika kadar okunabildiği için kredi ve model önce denetlenir.
        await aiCreditService.EnsureCreditAsync(companyId, AppCodes.StorefrontAssistant, cancellationToken);
        var model = await appModelService.ResolveAsync(KnowledgeBaseApps.StorefrontAssistant, companyId, cancellationToken)
            ?? throw StorefrontErrors.KnowledgeSuggestionModelMissing;

        // Asistan henüz kaydedilmediyse ürün satan site sayılır (ayarlardaki varsayılan).
        var mode = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .Select(w => w.AssistantMode)
            .FirstOrDefaultAsync(cancellationToken);
        var profile = StorefrontSiteReadProfile.For(mode);

        var pages = await siteReader.ReadAsync(address, profile.Mode, cancellationToken);
        if (pages.Count == 0)
            throw StorefrontErrors.KnowledgeSiteEmpty;

        // Pasif kayıtlar da verilir: kullanıcının kapattığı bilgi yeniden önerilmesin.
        var app = new KnowledgeBaseAppRequest(KnowledgeBaseApps.StorefrontAssistant);
        var types = (await knowledgeBaseService.GetMetaAsync(userId, app, cancellationToken)).Types
            .Where(t => t.Usage == KnowledgeBaseUsages.Knowledge)
            .ToList();
        var existing = (await knowledgeBaseService.GetEntriesAsync(userId, app, cancellationToken))
            .Where(e => e.Usage == KnowledgeBaseUsages.Knowledge)
            .ToList();

        var result = await openAiClient.SendChatCompletionAsync(
            StorefrontSiteKnowledgePrompt.Instructions(profile),
            [new OpenAiInputItem { Role = "user", Content = StorefrontSiteKnowledgePrompt.BuildMessage(existing, types, pages, profile) }],
            tools: null,
            logContext: new AiRequestLogContext(companyId, userId, Source: AiRequestSources.StorefrontSiteKnowledge),
            modelCandidates: model.ModelCodes,
            aiProviderId: model.AiProviderId,
            cancellationToken: cancellationToken);

        var suggestions = result.Success && result.Response is { } response ? StorefrontSiteKnowledgePrompt.Parse(response, types, pages) : null;
        if (suggestions is null)
        {
            logger.LogWarning("Siteden bilgi hazırlanamadı. Company={CompanyId}, Host={Host}, Error={Error}", companyId, address.Host, result.Error ?? "beklenmeyen biçim");
            throw StorefrontErrors.KnowledgeSiteAnalysisFailed;
        }

        // Aynı başlıktaki kayıt yalnız bilgisi farklıysa gösterilir; aynı başlıklı ikinci öneri gösterilmez.
        var existingTitles = existing.Select(e => e.Title.Trim()).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var items = suggestions
            .Where(s => s.Conflict is not null || !existingTitles.Contains(s.Title))
            .DistinctBy(s => s.Title, StringComparer.CurrentCultureIgnoreCase)
            .Take(profile.MaxItems)
            .ToList();
        return new SuggestStorefrontSiteKnowledgeResponse(
            pages.Select(p => new StorefrontSitePageResponse(p.Title, p.Url)).ToList(),
            items);
    }
}
