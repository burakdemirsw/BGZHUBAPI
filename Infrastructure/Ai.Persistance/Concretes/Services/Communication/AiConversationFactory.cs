using System;
using Ai.Domain.Entities;

namespace Ai.Persistance.Concretes.Services.Communication;

/// <summary>
/// Yeni AI sohbetinin başlangıç değerleri; AI Sohbet ekranından açılan ve müşteri kaydına bağlı açılan sohbette aynıdır.
/// </summary>
internal static class AiConversationFactory
{
    private static readonly Guid AiChatConversationTypeId = Guid.Parse("d4a13a08-777f-4f04-995b-5e57a46be8bb");

    /// <param name="sourceAppCode">Bağlı olduğu müşteri kaydının uygulaması; AI Sohbet ekranından açılıyorsa null.</param>
    /// <param name="sourceRecordId">Bağlı olduğu kayıt.</param>
    internal static Conversation Create(Guid companyId, string? sourceAppCode = null, Guid? sourceRecordId = null)
    {
        var now = DateTime.Now;
        return new Conversation
        {
            CompanyId = companyId,
            ConversationTypeId = AiChatConversationTypeId,
            SourceAppCode = sourceAppCode,
            SourceRecordId = sourceRecordId,
            LastMessageDate = now,
            CreatedDate = now,
            UpdatedDate = now
        };
    }
}
