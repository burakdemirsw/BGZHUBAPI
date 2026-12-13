using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Services;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <inheritdoc />
public sealed class StorefrontConversationBulkService(
    IStorefrontConversationService conversationService,
    ILogger<StorefrontConversationBulkService> logger) : IStorefrontConversationBulkService
{
    private const int MaxConversations = 100;

    private delegate Task BulkAction(IStorefrontConversationService service, Guid userId, Guid id, Guid? assigneeId, CancellationToken cancellationToken);

    private static readonly IReadOnlyDictionary<string, BulkAction> Actions = new Dictionary<string, BulkAction>(StringComparer.OrdinalIgnoreCase)
    {
        [StorefrontBulkActions.Archive] = (s, u, id, _, ct) => s.SetArchivedAsync(u, new SetStorefrontConversationArchivedRequest(id, true), ct),
        [StorefrontBulkActions.Unarchive] = (s, u, id, _, ct) => s.SetArchivedAsync(u, new SetStorefrontConversationArchivedRequest(id, false), ct),
        [StorefrontBulkActions.Read] = (s, u, id, _, ct) => s.MarkReadAsync(u, new StorefrontConversationIdRequest(id), ct),
        [StorefrontBulkActions.Unread] = (s, u, id, _, ct) => s.MarkUnreadAsync(u, new StorefrontConversationIdRequest(id), ct),
        [StorefrontBulkActions.AiPause] = (s, u, id, _, ct) => s.SetAiPausedAsync(u, new SetStorefrontConversationAiRequest(id, true), ct),
        [StorefrontBulkActions.AiResume] = (s, u, id, _, ct) => s.SetAiPausedAsync(u, new SetStorefrontConversationAiRequest(id, false), ct),
        [StorefrontBulkActions.Assign] = (s, u, id, assigneeId, ct) => s.AssignAsync(u, new AssignStorefrontConversationRequest(id, assigneeId), ct),
    };

    /// <inheritdoc />
    public async Task<StorefrontBulkActionResponse> ExecuteAsync(Guid userId, StorefrontBulkActionRequest request, CancellationToken cancellationToken = default)
    {
        var ids = ReadIds(request.Ids);
        if (!Actions.TryGetValue(request.Action?.Trim() ?? string.Empty, out var action))
            throw StorefrontErrors.BulkActionInvalid;

        var updatedCount = 0;
        foreach (var id in ids)
        {
            try
            {
                await action(conversationService, userId, id, request.AssigneeId, cancellationToken);
                updatedCount++;
            }
            catch (AppException ex)
            {
                logger.LogInformation("Toplu işlem sohbete uygulanamadı. Session={SessionId}, Action={Action}, Error={Error}", id, request.Action, ex.ErrorCode);
            }
        }

        return new StorefrontBulkActionResponse(updatedCount, ids.Count - updatedCount);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontConversationDetailResponse>> ExportAsync(Guid userId, ExportStorefrontConversationsRequest request, CancellationToken cancellationToken = default)
    {
        var conversations = new List<StorefrontConversationDetailResponse>();
        foreach (var id in ReadIds(request.Ids))
        {
            try
            {
                conversations.Add(await conversationService.GetDetailAsync(userId, new StorefrontConversationIdRequest(id), cancellationToken));
            }
            catch (AppException ex) when (ex.ErrorCode == StorefrontErrors.ConversationNotFound.ErrorCode)
            {
                logger.LogInformation("Dışa aktarılacak sohbet bulunamadı. Session={SessionId}", id);
            }
        }
        return conversations;
    }

    private static List<Guid> ReadIds(IReadOnlyList<Guid>? value)
    {
        var ids = value?.Where(id => id != Guid.Empty).Distinct().ToList() ?? [];
        return ids.Count is 0 or > MaxConversations ? throw StorefrontErrors.BulkSelectionInvalid(MaxConversations) : ids;
    }
}
