using System;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// Real-time chat bildirimleri için servis interface'i.
/// Webhook'lardan gelen mesajları client'lara push etmek için kullanılır.
/// </summary>
public interface IChatNotificationService
{
    /// <summary>
    /// Yeni mesaj geldiğinde conversation grubuna bildirim gönderir.
    /// </summary>
    Task NotifyNewMessageAsync(Guid conversationId, ChatMessageNotification message);

    /// <summary>
    /// Conversation listesi güncellendiğinde kullanıcıya bildirim gönderir.
    /// </summary>
    Task NotifyConversationUpdatedAsync(Guid conversationId, ConversationUpdateNotification update);

    /// <summary>
    /// Belirli bir kullanıcıya bildirim gönderir.
    /// </summary>
    Task NotifyUserAsync(Guid userId, string eventName, object data);

    /// <summary>
    /// Mesaj okundu bildirimi gönderir.
    /// </summary>
    Task NotifyMessageReadAsync(Guid conversationId, Guid messageId, Guid readByUserId);

    /// <summary>
    /// Yeni conversation oluşturulduğunda bildirim gönderir.
    /// </summary>
    Task NotifyNewConversationAsync(Guid userIntSmaId, NewConversationNotification conversation);
}

/// <summary>
/// Yeni mesaj bildirimi için DTO.
/// </summary>
public record ChatMessageNotification(
    Guid Id,
    Guid ConversationId,
    string? Text,
    string? ImageUrl,
    string? Source,
    bool IsRead,
    DateTime CreatedDate);

/// <summary>
/// Conversation güncelleme bildirimi için DTO.
/// </summary>
public record ConversationUpdateNotification(
    Guid ConversationId,
    string? LastMessage,
    Guid? LastMessageId,
    DateTime? LastMessageDate,
    int UnreadCount);

/// <summary>
/// Yeni conversation bildirimi için DTO.
/// </summary>
public record NewConversationNotification(
    Guid Id,
    Guid UserIntegrationUserSocialMediaAccountId,
    string CustomerName,
    string? CustomerPlatformUsername,
    DateTime CreatedDate);
