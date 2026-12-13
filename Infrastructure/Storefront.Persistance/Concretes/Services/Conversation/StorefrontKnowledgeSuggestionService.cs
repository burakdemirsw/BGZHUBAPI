using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <inheritdoc />
public class StorefrontKnowledgeSuggestionService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontReferenceRepository referenceRepository,
    IKnowledgeBaseService knowledgeBaseService,
    IAiAppModelService appModelService,
    IOpenAiClientService openAiClient,
    IAiCreditService aiCreditService,
    ILogger<StorefrontKnowledgeSuggestionService> logger) : IStorefrontKnowledgeSuggestionService
{
    private const int MaxConversations = 20;

    /// <inheritdoc />
    public async Task<SuggestStorefrontKnowledgeResponse> SuggestAsync(Guid userId, SuggestStorefrontKnowledgeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;

        var ids = (request.Ids ?? []).Distinct().ToList();
        if (ids.Count is 0 or > MaxConversations)
            throw StorefrontErrors.KnowledgeSuggestionSelectionInvalid(MaxConversations);

        var conversations = await GetConversationsAsync(companyId, ids, cancellationToken);
        if (conversations.Count == 0)
            throw StorefrontErrors.KnowledgeSuggestionNothingToAnalyze;

        await aiCreditService.EnsureCreditAsync(companyId, AppCodes.StorefrontAssistant, cancellationToken);
        var model = await appModelService.ResolveAsync(KnowledgeBaseApps.StorefrontAssistant, companyId, cancellationToken)
            ?? throw StorefrontErrors.KnowledgeSuggestionModelMissing;

        var entries = await knowledgeBaseService.GetPromptEntriesAsync(companyId, KnowledgeBaseApps.StorefrontAssistant, null, cancellationToken);
        var existing = entries.Where(e => e.Usage == KnowledgeBaseUsages.Knowledge).ToList();
        var (message, analyzedCount) = StorefrontKnowledgePromptBuilder.BuildMessage(existing, conversations);

        var result = await openAiClient.SendChatCompletionAsync(
            StorefrontKnowledgePromptBuilder.Instructions,
            [new OpenAiInputItem { Role = "user", Content = message }],
            tools: null,
            // SourceRecordId verilmez: sohbete yazılsaydı ziyaretçinin sohbet başına harcama sınırından düşerdi.
            logContext: new AiRequestLogContext(companyId, userId, Source: AiRequestSources.StorefrontKnowledge),
            modelCandidates: model.ModelCodes,
            aiProviderId: model.AiProviderId,
            cancellationToken: cancellationToken);

        var suggestions = result.Success && result.Response is { } response ? StorefrontKnowledgePromptBuilder.Parse(response) : null;
        if (suggestions is null)
        {
            logger.LogWarning("Sohbetlerden bilgi önerisi çıkarılamadı. Company={CompanyId}, Error={Error}", companyId, result.Error ?? "beklenmeyen biçim");
            throw StorefrontErrors.KnowledgeSuggestionFailed;
        }

        // Var olan başlık ya da aynı başlıklı ikinci öneri gösterilmez.
        var titles = existing.Select(e => e.Title.Trim()).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var items = suggestions.Where(s => titles.Add(s.Title)).Take(StorefrontKnowledgePromptBuilder.MaxSuggestions).ToList();
        return new SuggestStorefrontKnowledgeResponse(analyzedCount, items);
    }

    /// <summary>Şirketin seçilen sohbetlerinin yazılı mesajları, seçim sırasıyla. Ziyaretçinin hiç yazmadığı sohbet alınmaz.</summary>
    private async Task<List<IReadOnlyList<StorefrontKnowledgeSourceMessage>>> GetConversationsAsync(Guid companyId, List<Guid> ids, CancellationToken cancellationToken)
    {
        var sessionIds = await sessionRepository
            .GetWhere(s => s.CompanyId == companyId && ids.Contains(s.Id), tracking: false)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var rows = await messageRepository
            .GetWhere(m => sessionIds.Contains(m.SessionId) && m.Content != "", tracking: false)
            .OrderBy(m => m.CreatedDate)
            .Select(m => new { m.SessionId, m.RoleCode, m.Content, m.SenderUserId, m.IsLiked })
            .ToListAsync(cancellationToken);

        var bySession = rows.ToLookup(r => r.SessionId);
        return ids
            .Select(id => bySession[id].ToList())
            .Where(messages => messages.Any(m => m.RoleCode == StorefrontCodes.MessageRoles.Visitor))
            .Select(messages => (IReadOnlyList<StorefrontKnowledgeSourceMessage>)messages
                .Select(m => new StorefrontKnowledgeSourceMessage(m.RoleCode, m.Content, m.SenderUserId is null, m.IsLiked == false))
                .ToList())
            .ToList();
    }
}
