using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.Communication;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <inheritdoc />
public sealed class AiChatSourceService(
    IConversationRepository conversationRepository,
    IRoleMenuService roleMenuService,
    ISubscriptionOverviewService subscriptionService,
    IEnumerable<IAiChatSourceProvider> providers) : IAiChatSourceService
{
    /// <inheritdoc />
    public async Task<Guid?> FindConversationIdAsync(Guid userId, Guid companyId, AiChatSourceRequest source, CancellationToken cancellationToken = default)
    {
        var provider = await RequireProviderAsync(userId, source, cancellationToken);
        return await FindIdAsync(companyId, provider.AppCode, source.RecordId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Guid> OpenConversationAsync(Guid userId, Guid companyId, AiChatSourceRequest source, CancellationToken cancellationToken = default)
    {
        var provider = await RequireProviderAsync(userId, source, cancellationToken);
        if (await FindIdAsync(companyId, provider.AppCode, source.RecordId, cancellationToken) is { } existingId)
            return existingId;

        if (await provider.FindCustomerAsync(companyId, source.RecordId, cancellationToken) is null)
            throw AppErrors.AiChatSourceNotFound;

        var conversation = AiConversationFactory.Create(companyId, provider.AppCode, source.RecordId);
        await conversationRepository.AddAsync(conversation);

        try
        {
            await conversationRepository.SaveChangesAsync();
            return conversation.Id;
        }
        catch (DbUpdateException)
        {
            // Aynı müşteriyi iki kullanıcı aynı anda açtı: kayıt başına tek sohbet vardır (UQ_Conversations_Source)
            if (await FindIdAsync(companyId, provider.AppCode, source.RecordId, cancellationToken) is { } openedId)
                return openedId;
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<AiChatSourceCustomer?> FindCustomerAsync(Guid companyId, AiChatSourceRequest source, CancellationToken cancellationToken = default)
        => FindProvider(source.AppCode) is { } provider
            ? await provider.FindCustomerAsync(companyId, source.RecordId, cancellationToken)
            : null;

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        Guid companyId, IReadOnlyCollection<AiChatSourceRequest> sources, CancellationToken cancellationToken = default)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var appSources in sources.GroupBy(source => source.AppCode, StringComparer.OrdinalIgnoreCase))
        {
            if (FindProvider(appSources.Key) is not { } provider)
                continue;

            var recordIds = appSources.Select(source => source.RecordId).Distinct().ToList();
            foreach (var (recordId, name) in await provider.GetCustomerNamesAsync(companyId, recordIds, cancellationToken))
                names[recordId] = name;
        }

        return names;
    }

    private IAiChatSourceProvider? FindProvider(string? appCode)
        => providers.FirstOrDefault(provider => string.Equals(provider.AppCode, appCode, StringComparison.OrdinalIgnoreCase));

    /// <summary>Müşterinin bilgisi AI'a gittiği için kaydın kendi ekranını göremeyen kullanıcı AI sohbetini de açamaz.</summary>
    private async Task<IAiChatSourceProvider> RequireProviderAsync(Guid userId, AiChatSourceRequest source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (FindProvider(source.AppCode) is not { } provider || !await roleMenuService.IsUserAuthorizedMenuAsync(userId, provider.MenuUrl))
            throw AppErrors.AiChatSourceNotFound;

        return await subscriptionService.CanUseAppAsync(userId, provider.AppCode, cancellationToken)
            ? provider
            : throw AppErrors.AppNotInPlan;
    }

    private Task<Guid?> FindIdAsync(Guid companyId, string appCode, Guid recordId, CancellationToken cancellationToken)
        => conversationRepository
            .GetWhere(c => c.CompanyId == companyId && c.SourceAppCode == appCode && c.SourceRecordId == recordId, tracking: false)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
}
