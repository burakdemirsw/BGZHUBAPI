using Api.Hubs;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Microsoft.AspNetCore.SignalR;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Services;
using Storefront.Domain.Constants;

namespace Api.Services;

/// <summary>
/// Web Sitesi AI Asistanı sohbetindeki değişikliği şirketin açık Sohbetler ekranlarına SignalR ile iletir.
/// Gönderim hatası sohbeti bozmaz: yalnız loglanır, panel kendi yenilemesiyle yakalar. Değişen sohbet Mesaj Merkezi'nin de
/// sırasına yazılır (beklemez).
/// </summary>
public sealed class StorefrontChatNotifier(IHubContext<StorefrontChatHub> hubContext, IInboxProjectionQueue inboxQueue, ILogger<StorefrontChatNotifier> logger) : IStorefrontChatNotifier
{
    /// <inheritdoc />
    public async Task NotifyAsync(Guid companyId, StorefrontChatActivityNotification notification)
    {
        if (notification.Kind == StorefrontCodes.ActivityKinds.Typing)
            inboxQueue.EnqueueTyping(companyId, notification.SessionId);
        else
            inboxQueue.Enqueue(InboxCodes.Sources.StorefrontChat, notification.SessionId);

        try
        {
            await hubContext.Clients.Group(StorefrontChatHub.CompanyGroup(companyId))
                .SendAsync(StorefrontChatHub.ActivityEvent, notification);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Sohbet bildirimi gönderilemedi: SessionId={SessionId}", notification.SessionId);
        }
    }
}
