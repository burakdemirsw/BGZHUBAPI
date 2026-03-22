using System;
using System.Collections.Generic;

namespace Application.DTOs.Chat;

// ══════════════════════════════════════
//  SIDEBAR
// ══════════════════════════════════════

/// <summary>
/// Sidebar'daki conversation tipi öğesi (Gelen Mesajlar, Arşivlenenler, Kilitlenenler)
/// </summary>
public record ConversationTypeSidebarItem(
    string Type,            // messages | archived-messages | locked-messages
    string Label,           // Gelen Mesajlar, Arşivlenenler, Kilitlenenler
    int Count);             // Badge sayısı

/// <summary>
/// Sidebar için tüm conversation tiplerinin sayıları
/// </summary>
public record ConversationSidebarResponse(
    List<ConversationTypeSidebarItem> Items);

// ══════════════════════════════════════
//  CONVERSATION HEADERS (Liste)
// ══════════════════════════════════════

/// <summary>
/// Conversation'a ait etiket özeti
/// </summary>
public record ConversationTagItem(
    Guid Id,
    string Name,
    string? ColorCode);

/// <summary>
/// Conversation'a ait not özeti
/// </summary>
public record ConversationNoteItem(
    Guid Id,
    string NoteText,
    DateTime CreatedDate);

/// <summary>
/// Sohbet listesindeki conversation başlığı
/// </summary>
public record ConversationHeader(
    Guid Id,
    string CustomerName,
    string CustomerInitials,
    string CustomerAvatarColor,
    string? SocialMediaPhotoUrl,
    string? IntegrationPhotoUrl,
    string? LastMessage,
    Guid? LastMessageId,
    DateTime? LastMessageDate,
    int UnreadCount,
    bool IsFavorite,
    bool IsBlocked,
    List<ConversationTagItem> Tags,
    List<ConversationNoteItem> Notes);

/// <summary>
/// Kullanıcının sohbet listesi için response
/// </summary>
public record ConversationListResponse(
    List<ConversationHeader> Conversations,
    int TotalCount);

// ══════════════════════════════════════
//  CHAT MESSAGES (Detay)
// ══════════════════════════════════════

/// <summary>
/// Sohbet mesajı
/// </summary>
public record ChatMessage(
    Guid Id,
    Guid ConversationId,
    string? Text,
    string? ImageUrl,
    string? Source,           // customer | operator | ai
    bool IsRead,
    DateTime CreatedDate);

/// <summary>
/// Conversation mesajları için response
/// </summary>
public record ConversationMessagesResponse(
    Guid ConversationId,
    string CustomerName,
    string? CustomerPlatformUsername,
    List<ChatMessage> Messages,
    int TotalCount);

// ══════════════════════════════════════
//  REQUEST DTOs
// ══════════════════════════════════════

/// <summary>
/// Sohbet listesi için filtre parametreleri
/// </summary>
public record GetConversationsRequest(
    string? Type = "messages",     // messages | archived-messages | locked-messages
    int Page = 1,
    int PageSize = 50,
    string? SearchTerm = null);
