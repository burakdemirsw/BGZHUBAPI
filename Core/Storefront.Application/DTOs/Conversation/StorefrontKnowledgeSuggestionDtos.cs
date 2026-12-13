using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Conversation;

/// <summary>Önerinin türü.</summary>
public static class StorefrontKnowledgeSuggestionKinds
{
    /// <summary>Bilgi temsilcinin cevabında geçiyor; metni hazır gelir.</summary>
    public const string Answer = "answer";

    /// <summary>Ziyaretçi sordu ama mağazanın cevabı yok; metni kullanıcı yazar.</summary>
    public const string Missing = "missing";
}

/// <summary>Bilgi Bankası önerisi çıkarılacak sohbetler (en fazla 20). Şirket oturumdaki kullanıcıdan çözülür.</summary>
public record SuggestStorefrontKnowledgeRequest(IReadOnlyList<Guid>? Ids);

/// <summary>
/// Kaydedilmemiş öneri. Kind: StorefrontKnowledgeSuggestionKinds. Content yalnız answer türünde dolu. Question:
/// ziyaretçinin örnek sorusu. Reason: önerinin sohbetteki dayanağı, kısa.
/// </summary>
public record StorefrontKnowledgeSuggestionResponse(
    string Kind,
    string Title,
    string? Content,
    string? Question,
    string? Reason);

/// <summary>ConversationCount: incelenen sohbet sayısı (yazışması olmayan ya da sınıra sığmayan sohbet sayılmaz).</summary>
public record SuggestStorefrontKnowledgeResponse(
    int ConversationCount,
    IReadOnlyList<StorefrontKnowledgeSuggestionResponse> Items);
