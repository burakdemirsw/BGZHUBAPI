using System;
using System.Collections.Generic;

namespace Ai.Application.DTOs.Chat;

/// <summary>Yanında AI'ya soru sorulan müşteri kaydı (ör. Sohbetler ekranındaki site sohbeti).</summary>
/// <param name="AppCode">Kaydın uygulaması (<c>AppCodes</c>, ör. STOREFRONT_ASSISTANT).</param>
/// <param name="RecordId">Kaydın o uygulamadaki kimliği (STOREFRONT_ASSISTANT'ta sohbet).</param>
public sealed record AiChatSourceRequest(string AppCode, Guid RecordId);

/// <summary>AI sohbetinin bağlı olduğu müşteri kaydı; AI Sohbet ekranında açılan sohbette yoktur.</summary>
/// <param name="CustomerName">Müşterinin adı, bilinmiyorsa telefonu; ikisi de yoksa null.</param>
public sealed record ConversationSource(string AppCode, Guid RecordId, string? CustomerName);

/// <summary>AI'a hazır verilen müşteri bilgisi. Ad ve telefonu müşteri kendisi yazmış olabilir: güvenilir metin sayılmaz.</summary>
/// <param name="IsPhoneVerified">Telefon bu sohbette SMS koduyla doğrulandı.</param>
/// <param name="OrderNumbers">Bu sohbette verilen siparişlerin numaraları, en yeni önce.</param>
public sealed record AiChatSourceCustomer(
    string? Name,
    string? Phone,
    bool IsPhoneVerified,
    string? Email,
    IReadOnlyList<string> OrderNumbers);
