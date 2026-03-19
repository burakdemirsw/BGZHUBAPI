using System;
using System.Threading.Tasks;
using Api.Hubs;
using Application.Services;
using Microsoft.AspNetCore.SignalR;

namespace Api.Services;

/// <summary>
/// SignalR üzerinden real-time chat bildirimleri gönderen servis.
/// </summary>
public class ChatNotificationService : IChatNotificationService
{
    private readonly IHubContext<ChatHub> _chatHub;

    public ChatNotificationService(IHubContext<ChatHub> chatHub)
    {
        _chatHub = chatHub;
    }

    /// <inheritdoc />
    public async Task NotifyNewMessageAsync(Guid conversationId, ChatMessageNotification message)
    {
        await _chatHub.Clients
            .Group($"conv_{conversationId}")
            .SendAsync("NewMessage", message);
    }

    /// <inheritdoc />
    public async Task NotifyConversationUpdatedAsync(Guid conversationId, ConversationUpdateNotification update)
    {
        await _chatHub.Clients
            .Group($"conv_{conversationId}")
            .SendAsync("ConversationUpdated", update);
    }

    /// <inheritdoc />
    public async Task NotifyUserAsync(Guid userId, string eventName, object data)
    {
        await _chatHub.Clients
            .Group($"user_{userId}")
            .SendAsync(eventName, data);
    }

    /// <inheritdoc />
    public async Task NotifyMessageReadAsync(Guid conversationId, Guid messageId, Guid readByUserId)
    {
        await _chatHub.Clients
            .Group($"conv_{conversationId}")
            .SendAsync("MessageRead", new
            {
                ConversationId = conversationId,
                MessageId = messageId,
                ReadBy = readByUserId,
                ReadAt = DateTime.UtcNow
            });
    }

    /// <inheritdoc />
    public async Task NotifyNewConversationAsync(Guid socialMediaAccountId, NewConversationNotification conversation)
    {
        // Sosyal medya hesabını dinleyen kullanıcılara bildir
        // Bu durumda kullanıcılar OnConnectedAsync'de zaten gruplara katılıyor
        // Yeni conversation geldiğinde sidebar güncellenmeli
        await _chatHub.Clients
            .All // veya belirli kullanıcı gruplarına
            .SendAsync("NewConversation", conversation);
    }
}
