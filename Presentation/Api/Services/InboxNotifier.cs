using Api.Hubs;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Microsoft.AspNetCore.SignalR;

namespace Api.Services;

/// <summary>Değişen konuşmayı şirketin açık Mesaj Merkezi ekranlarına iletir. Hata yalnız loglanır; ekran kendi yenilemesiyle yakalar.</summary>
public sealed class InboxNotifier(IHubContext<InboxHub> hubContext, ILogger<InboxNotifier> logger) : IInboxNotifier
{
    /// <inheritdoc />
    public async Task NotifyAsync(Guid companyId, InboxActivityNotification notification)
    {
        try
        {
            await hubContext.Clients.Group(InboxHub.CompanyGroup(companyId)).SendAsync(InboxHub.ActivityEvent, notification);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Mesaj Merkezi bildirimi gönderilemedi: ConversationId={ConversationId}", notification.ConversationId);
        }
    }
}
