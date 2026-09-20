using Api.Hubs;
using Ai.Application.Services;
using Microsoft.AspNetCore.SignalR;

namespace Api.Services;

/// <summary>
/// SignalR üzerinden gerçek zamanlı chat bildirimleri gönderir.
/// Arka planda üretilen AI yanıtları bu servis ile konuşma grubuna push edilir.
/// </summary>
public sealed class ChatNotificationService : IChatNotificationService
{
    private readonly IHubContext<PresenceHub> _hubContext;

    public ChatNotificationService(IHubContext<PresenceHub> hubContext)
    {
        _hubContext = hubContext;
    }

    /// <inheritdoc />
    public Task NotifyNewMessageAsync(Guid conversationId, ChatMessageNotification message)
        => _hubContext.Clients.Group(PresenceHub.ConversationGroup(conversationId)).SendAsync("NewMessage", message);

    /// <inheritdoc />
    public Task NotifyConversationUpdatedAsync(Guid conversationId, ConversationUpdateNotification update)
        => _hubContext.Clients.Group(PresenceHub.ConversationGroup(conversationId)).SendAsync("ConversationUpdated", update);

    /// <inheritdoc />
    public Task NotifyUserAsync(Guid userId, string eventName, object data)
        => _hubContext.Clients.Group(PresenceHub.UserGroup(userId)).SendAsync(eventName, data);

    /// <inheritdoc />
    public Task NotifyMessageReadAsync(Guid conversationId, Guid messageId, Guid readByUserId)
        => _hubContext.Clients.Group(PresenceHub.ConversationGroup(conversationId))
            .SendAsync("MessageRead", new { ConversationId = conversationId, MessageId = messageId, ReadByUserId = readByUserId });

    /// <inheritdoc />
    public Task NotifyNewConversationAsync(Guid userIntSmaId, NewConversationNotification conversation)
        => _hubContext.Clients.Group(PresenceHub.SocialMediaAccountGroup(userIntSmaId)).SendAsync("NewConversation", conversation);
}
