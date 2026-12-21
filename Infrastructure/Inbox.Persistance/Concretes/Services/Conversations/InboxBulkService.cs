using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Inbox.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Inbox.Persistance.Concretes.Services.Conversations;

/// <inheritdoc />
public sealed class InboxBulkService(IInboxService inboxService, ILogger<InboxBulkService> logger) : IInboxBulkService
{
    private const int MaxConversations = 100;

    private static readonly IReadOnlyDictionary<string, Func<Guid?, InboxStateChange>> Actions =
        new Dictionary<string, Func<Guid?, InboxStateChange>>(StringComparer.OrdinalIgnoreCase)
        {
            [InboxBulkActions.Archive] = _ => new InboxStateChange(InboxStateChangeKind.Archive, true),
            [InboxBulkActions.Unarchive] = _ => new InboxStateChange(InboxStateChangeKind.Archive, false),
            [InboxBulkActions.Read] = _ => new InboxStateChange(InboxStateChangeKind.Read),
            [InboxBulkActions.Unread] = _ => new InboxStateChange(InboxStateChangeKind.Unread),
            [InboxBulkActions.AiPause] = _ => new InboxStateChange(InboxStateChangeKind.AiPause, true),
            [InboxBulkActions.AiResume] = _ => new InboxStateChange(InboxStateChangeKind.AiPause, false),
            [InboxBulkActions.Assign] = assigneeId => new InboxStateChange(InboxStateChangeKind.Assign, AssigneeId: assigneeId),
        };

    /// <inheritdoc />
    public async Task<InboxBulkActionResponse> ExecuteAsync(Guid userId, InboxBulkActionRequest request, CancellationToken cancellationToken = default)
    {
        var ids = request.Ids?.Where(id => id != Guid.Empty).Distinct().ToList() ?? [];
        if (ids.Count is 0 or > MaxConversations)
            throw InboxErrors.BulkSelectionInvalid(MaxConversations);
        if (!Actions.TryGetValue(request.Action?.Trim() ?? string.Empty, out var buildChange))
            throw InboxErrors.BulkActionInvalid;

        var change = buildChange(request.AssigneeId);
        var updatedCount = 0;
        foreach (var id in ids)
        {
            try
            {
                await inboxService.ChangeStateAsync(userId, id, change, cancellationToken);
                updatedCount++;
            }
            catch (AppException ex)
            {
                logger.LogInformation("Toplu işlem konuşmaya uygulanamadı. Conversation={ConversationId}, Action={Action}, Error={Error}", id, request.Action, ex.ErrorCode);
            }
        }

        return new InboxBulkActionResponse(updatedCount, ids.Count - updatedCount);
    }
}
