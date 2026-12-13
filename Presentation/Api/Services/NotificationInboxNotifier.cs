using Api.Hubs;
using Application.Services;
using Microsoft.AspNetCore.SignalR;

namespace Api.Services;

/// <summary>
/// Yeni bildirimi kullanıcının açık sekmelerine iletir; her sekme zaten <see cref="PresenceHub"/>'a bağlıdır. Hata yalnız
/// loglanır; zil açılınca ya da sekmeye dönülünce liste yine okunur.
/// </summary>
public sealed class NotificationInboxNotifier(IHubContext<PresenceHub> hubContext, ILogger<NotificationInboxNotifier> logger) : INotificationInboxNotifier
{
    /// <inheritdoc />
    public async Task NotifyAsync(IReadOnlyCollection<Guid> userIds)
    {
        try
        {
            await hubContext.Clients.Groups(userIds.Select(PresenceHub.UserGroup)).SendAsync(PresenceHub.NotificationReceivedEvent);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Yeni bildirim açık sayfalara iletilemedi. Alıcı sayısı: {Count}", userIds.Count);
        }
    }
}
