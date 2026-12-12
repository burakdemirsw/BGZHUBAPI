using Api.Hubs;
using Microsoft.AspNetCore.SignalR;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Services;

namespace Api.Services;

/// <summary>
/// E-Ticaret AI Asistanı sohbetindeki değişikliği şirketin açık Sohbetler ekranlarına SignalR ile iletir.
/// Gönderim hatası sohbeti bozmaz: yalnız loglanır, panel kendi yenilemesiyle yakalar.
/// </summary>
public sealed class StorefrontChatNotifier(IHubContext<StorefrontChatHub> hubContext, ILogger<StorefrontChatNotifier> logger) : IStorefrontChatNotifier
{
    /// <inheritdoc />
    public async Task NotifyAsync(Guid companyId, StorefrontChatActivityNotification notification)
    {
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
