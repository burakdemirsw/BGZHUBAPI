using System;
using Ai.Application.DTOs.KnowledgeBase;

namespace Ai.Application.DTOs.Chat;

/// <summary>
/// AI Sohbet'in telefon bildirimi tipleri (dbo.PushNotificationTypes.Code). Tipler
/// AiChatPushNotificationTypeProvider'da tanımlıdır; şirket Bildirim Ayarları'ndan aç / kapatır.
/// </summary>
public static class AiChatPushTypes
{
    /// <summary>Uygulama Tanımları'ndaki uygulama kodu.</summary>
    public const string AppCode = KnowledgeBaseApps.AiChat;

    /// <summary>Bildirimi alacak kullanıcının rolünde olması gereken menü.</summary>
    public const string MenuUrl = "/ai-chat";

    /// <summary>Kullanıcının sorusuna cevap geldi ve kullanıcı cevabı görmedi.</summary>
    public const string AnswerReady = "AC_ANSWER_READY";
}

/// <summary>Görülmediyse bildirimi gönderilecek AI cevabı.</summary>
/// <param name="UserId">Soruyu soran kullanıcı; bildirim yalnız ona gider.</param>
/// <param name="MessageId">Asistanın mesajı; ekranda görülünce okundu işaretlenir.</param>
/// <param name="Question">Kullanıcının sorusu (bildirim metni).</param>
public record AiChatAnswerPush(Guid CompanyId, Guid UserId, Guid ConversationId, Guid MessageId, string Question);
