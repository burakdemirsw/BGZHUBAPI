using System;
using Ai.Domain.Entities;

namespace Ai.Persistance.Concretes.Services.Communication;

/// <summary>
/// Yeni AI sohbetinin başlangıç değerleri (AI Sohbet ekranından açılan sohbet; müşteri kaydına bağlı yeni sohbet açılmaz).
/// </summary>
internal static class AiConversationFactory
{
    private static readonly Guid AiChatConversationTypeId = Guid.Parse("d4a13a08-777f-4f04-995b-5e57a46be8bb");

    internal static Conversation Create(Guid companyId)
    {
        var now = DateTime.Now;
        return new Conversation
        {
            CompanyId = companyId,
            ConversationTypeId = AiChatConversationTypeId,
            LastMessageDate = now,
            CreatedDate = now,
            UpdatedDate = now
        };
    }
}
