using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Inbox.Application.DTOs;
using Inbox.Application.Repositories;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Inbox.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Inbox.Persistance.Concretes.Services.Conversations;

/// <summary>
/// Durumu kendisi tutmayan kanalın (Instagram) "AI durduruldu" bilgisi Sohbetler'in satırındadır; asistan buradan okur ve
/// temsilci yazınca buraya yazar. Panelden değişikliği <see cref="InboxService.ChangeStateAsync"/> yapar.
/// </summary>
public sealed class InboxAiPauseState(
    IInboxRepository<InboxConversation> conversationRepository,
    IInboxNotifier notifier) : IConversationAiPauseState
{
    /// <inheritdoc />
    public Task<bool> IsPausedAsync(Guid conversationId, CancellationToken cancellationToken = default)
        => conversationRepository
            .GetWhere(c => c.Id == conversationId, tracking: false)
            .Select(c => c.IsAiPaused)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<bool> PauseAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var row = await conversationRepository.GetWhere(c => c.Id == conversationId).FirstOrDefaultAsync(cancellationToken);
        if (row is null || row.IsAiPaused)
            return false;

        row.IsAiPaused = true;
        row.UpdatedDate = DateTime.UtcNow;
        await conversationRepository.SaveChangesAsync();
        await notifier.NotifyAsync(row.CompanyId, new InboxActivityNotification(
            conversationId, InboxCodes.ActivityKinds.State, Type: InboxCodes.ConversationTypes.NameOf(row.TypeCode)));
        return true;
    }
}
