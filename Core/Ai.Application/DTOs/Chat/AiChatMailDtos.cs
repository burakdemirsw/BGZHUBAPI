#nullable enable

using System;
using System.Collections.Generic;

namespace Ai.Application.DTOs.Chat;

/// <summary>AI Sohbet cevabının maille gönderilmesi (cevabın altındaki "Mail ile gönder").</summary>
/// <param name="ConversationId">Cevabın sohbeti.</param>
/// <param name="MessageId">Gönderilecek AI cevabı.</param>
/// <param name="Recipients">Alıcı adresleri; en çok 10.</param>
/// <param name="Subject">Mailin konusu; boşsa sorudan üretilir.</param>
/// <param name="Note">Mailin başına yazılacak not.</param>
/// <param name="AllowExternal">Şirket kullanıcısı olmayan adreslere gitmesini kullanıcı onayladı.</param>
/// <param name="ToSelf">"Bana gönder": mail yalnız kullanıcının kendi adresine gider, <paramref name="Recipients"/> okunmaz.</param>
public sealed record SendAiChatAnswerMailRequest(
    Guid ConversationId,
    Guid MessageId,
    List<string>? Recipients,
    string? Subject,
    string? Note,
    bool AllowExternal,
    bool ToSelf = false);

/// <param name="Status"><c>sent</c> ya da <c>partial</c> (bir kısmına gönderilemedi).</param>
/// <param name="SentCount">Ulaşan mail adedi.</param>
/// <param name="HasAttachment">Cevaptaki liste Excel olarak eklendi.</param>
/// <param name="ErrorMessage">Ulaşmayan adresler.</param>
public sealed record AiChatMailResponse(string Status, int SentCount, bool HasAttachment, string? ErrorMessage);
