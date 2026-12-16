using System;
using System.Collections.Generic;
using Ai.Application.Services;
using Application.DTOs.Billing;
using Domain.Enums;

namespace Ai.Application.DTOs.Chat;

// ══════════════════════════════════════
//  SIDEBAR
// ══════════════════════════════════════

/// <summary>
/// Sidebar'daki conversation tipi öğesi (Gelen Mesajlar, Arşivlenenler, Kilitlenenler, Temsilciye Aktarılanlar)
/// </summary>
public record ConversationTypeSidebarItem(
    ConversationFilterType Type,
    string Label,           // Gelen Mesajlar, Arşivlenenler, Kilitlenenler, Temsilciye Aktarılanlar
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
/// <param name="Source">Sohbetin bağlı olduğu müşteri kaydı (ör. site sohbeti); AI Sohbet'te açılan sohbette null.</param>
/// <param name="FirstMessage">Kullanıcının ilk sorusu (kısaltılmış); listede sohbetin adı olur.</param>
/// <param name="StartedBy">Sohbeti başlatan (ilk soruyu soran) kullanıcı; bilinmiyorsa null.</param>
/// <param name="Title">Kullanıcının verdiği ad (firmada ortak); verilmediyse null.</param>
/// <param name="IsPinned">Listeyi okuyan kullanıcı sohbeti sabitledi.</param>
/// <param name="SectionId">Listeyi okuyan kullanıcının sohbeti koyduğu bölüm; yoksa null.</param>
public record ConversationHeader(
    Guid Id,
    string CustomerName,
    string CustomerInitials,
    string CustomerAvatarColor,
    string? LastMessage,
    Guid? LastMessageId,
    DateTime? LastMessageDate,
    int UnreadCount,
    bool IsFavorite,
    bool IsBlocked,
    bool IsArchived,
    bool IsEscalateToHuman,
    bool IsTest,
    ConversationSource? Source = null,
    string? FirstMessage = null,
    ConversationStarter? StartedBy = null,
    string? Title = null,
    bool IsPinned = false,
    Guid? SectionId = null);

/// <summary>
/// Sohbeti başlatan kullanıcı. Firmanın sohbetleri ortak listelendiği için kimin sohbeti olduğu gösterilir.
/// </summary>
/// <param name="IsMe">Listeyi okuyan kullanıcının kendi sohbeti.</param>
public record ConversationStarter(string Name, bool IsMe);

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
/// <param name="SenderName">Soruyu başka bir kullanıcı sorduysa adı; kendi sorusunda, AI cevabında ve soran bilinmiyorsa null.</param>
/// <param name="IsMine">Soruyu sohbeti okuyan kullanıcı sordu; AI cevabında false.</param>
/// <param name="FollowUpQuestions">AI cevabının altında düğme olarak gösterilen devam soruları; yoksa null.</param>
/// <param name="Sources">AI cevabının dayandığı internet sayfaları (metinde <c>[1]</c>); yoksa null.</param>
/// <param name="Summary">AI cevabının adımları, süresi ve durdurulup durdurulmadığı; eski cevapta ve soruda null.</param>
/// <param name="Attachments">Soruya eklenen dosyalar; yoksa null.</param>
/// <param name="Memories">AI cevabı hazırlanırken hafızada yapılan değişiklikler; yoksa null.</param>
public record ChatMessage(
    Guid Id,
    Guid ConversationId,
    string? Text,
    string? ImageUrl,
    string? Source,           // customer | operator | ai
    bool IsRead,
    DateTime CreatedDate,
    string? ResponseType = null,
    List<AiChatContentBlock>? Blocks = null,
    List<AiChatToolPayload>? ToolPayloads = null,
    bool HasImage = false,
    string? AiImageUrl = null,
    bool HasExcel = false,
    string? ExcelUrl = null,
    bool? IsLiked = null,
    string? SenderName = null,
    List<string>? FollowUpQuestions = null,
    bool IsMine = false,
    List<AiAnswerSource>? Sources = null,
    AiChatRunSummary? Summary = null,
    List<AiChatAttachmentResponse>? Attachments = null,
    List<AiChatMemoryNote>? Memories = null);

/// <summary>
/// Conversation detay bilgileri (mesajlar, etiketler, notlar, müşteri detayı, siparişler)
/// </summary>
/// <param name="Source">Sohbetin bağlı olduğu müşteri kaydı (ör. site sohbeti); AI Sohbet'te açılan sohbette null.</param>
/// <param name="IsArchived">Sohbet arşivde; yeniden soru sorulunca listeye döner.</param>
/// <param name="IsAnswering">Son soruya şu an cevap yazılıyor; derin araştırma dakikalar sürebilir, ekran bu sürece bekler.</param>
/// <param name="Progress">Hazırlanan cevabın adımları; cevap hazırlanmıyorsa ya da henüz sıradaysa null.</param>
public record ConversationMessagesResponse(
    Guid ConversationId,
    ConversationCustomerDetail? CustomerDetail,
    List<ChatMessage> Messages,
    List<ConversationTagItem> Tags,
    List<ConversationNoteItem> Notes,
    List<ConversationOrderSummary> Orders,
    int TotalCount,
    ConversationSource? Source = null,
    bool IsArchived = false,
    bool IsAnswering = false,
    AiChatProgress? Progress = null);

/// <summary>
/// Conversation reply işleminden dönen detaylı yanıt.
/// </summary>
public record ConversationReplyResponse(
    ConversationMessagesResponse Conversation,
    AiChatResponse AiResponse,
    ConversationStatsResponse Stats);

/// <summary>
/// Conversation'ın kümülatif kullanım istatistikleri (chat header / kullanım paneli için).
/// </summary>
public record ConversationStatsResponse(
    Guid ConversationId,
    int TotalMessageCount,
    int UserMessageCount,
    int AssistantMessageCount,
    int ToolCallCount,
    long TotalInputTokens,
    long TotalOutputTokens,
    long TotalTokens,
    decimal? TotalCostUsd,
    int AiRequestCount,
    int FailedAiRequestCount,
    long? AverageAiRequestDurationMs,
    string? LastModel,
    DateTime? FirstMessageDate,
    DateTime? LastMessageDate,
    AiCreditStatus? AiCredit);

/// <summary>
/// Conversation detayındaki müşteri bilgisi
/// </summary>
public record ConversationCustomerDetail(
    Guid CustomerId,
    string? FirstName,
    string? LastName,
    string PlatformUsername,
    string PlatformName,
    byte Status,
    bool IsBlocked,
    List<ConversationCustomerContact> Contacts,
    List<ConversationCustomerAddress> Addresses);

/// <summary>
/// Müşteri iletişim bilgisi özeti
/// </summary>
public record ConversationCustomerContact(
    Guid Id,
    string ContactTypeName,
    string Value,
    bool IsDefault);

/// <summary>
/// Müşteri adres özeti
/// </summary>
public record ConversationCustomerAddress(
    Guid Id,
    string? CityName,
    string? DistrictName,
    string AddressLine,
    bool IsDefault);

/// <summary>
/// Conversation detayındaki sipariş özeti
/// </summary>
public record ConversationOrderSummary(
    Guid OrderId,
    string? IntegrationOrderNo,
    string? OrderStatusName,
    string? PaymentTypeName,
    DateOnly OrderDate,
    string CurrencyCode,
    decimal TotalAmount,
    int ItemCount,
    bool IsCompleted,
    bool IsCancel,
    DateTime CreatedDate);

/// <summary>
/// Mesaja verilen like/dislike geri bildiriminin gerekçesi
/// </summary>
public record MessageReactionReasonResponse(
    Guid Id,
    Guid MessageId,
    Guid UserId,
    bool IsLiked,
    string Reason,
    string? Description,
    DateTime CreatedDate);

// ══════════════════════════════════════
//  REQUEST DTOs
// ══════════════════════════════════════

/// <summary>
/// Sohbet listesi için filtre parametreleri
/// </summary>
/// <param name="Group">Kullanıcının sabitledikleri ya da gruplanmamış sohbetler; <paramref name="SectionId"/> verilirse okunmaz.</param>
/// <param name="SectionId">Kullanıcının bu bölümündeki sohbetler; sabitlenenler bölümde değil sabitlenenlerde listelenir.</param>
public record GetConversationsRequest(
    ConversationFilterType Type = ConversationFilterType.Messages,
    int Page = 1,
    int PageSize = 50,
    string? SearchTerm = null,
    ConversationListGroup Group = ConversationListGroup.All,
    Guid? SectionId = null);
