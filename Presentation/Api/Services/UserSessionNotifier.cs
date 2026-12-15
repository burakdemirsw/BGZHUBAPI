using Api.Hubs;
using Application.Services;
using Microsoft.AspNetCore.SignalR;

namespace Api.Services;

/// <summary>
/// Yeni girişi ve şifre değişikliğini kullanıcının açık sekmelerine <see cref="PresenceHub"/> üzerinden iletir; oturumu kapanan
/// sekme hemen giriş ekranına döner. Hata yalnız loglanır: haberi almayan sayfa sonraki isteğinde 401 alır.
/// </summary>
public sealed class UserSessionNotifier(IHubContext<PresenceHub> hubContext, ILogger<UserSessionNotifier> logger) : IUserSessionNotifier
{
    /// <inheritdoc />
    public Task NotifyStartedAsync(Guid userId, Guid sessionId) => SendAsync(userId, PresenceHub.SessionStartedEvent, sessionId);

    /// <inheritdoc />
    public Task NotifyAllClosedAsync(Guid userId) => SendAsync(userId, PresenceHub.SessionsClosedEvent);

    private async Task SendAsync(Guid userId, string eventName, params object?[] args)
    {
        try
        {
            await hubContext.Clients.Group(PresenceHub.UserGroup(userId)).SendCoreAsync(eventName, args);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Oturum haberi açık sayfalara iletilemedi: {Event}, {UserId}", eventName, userId);
        }
    }
}
