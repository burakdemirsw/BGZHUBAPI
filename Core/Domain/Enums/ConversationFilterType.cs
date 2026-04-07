using System.Text.Json.Serialization;

namespace Domain.Enums;

/// <summary>
/// Conversation listesi filtreleme tiplerini belirler.
/// JSON serialization'da kebab-case string olarak kullanılır.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ConversationFilterType>))]
public enum ConversationFilterType
{
    /// <summary>
    /// Gelen mesajlar (varsayılan).
    /// </summary>
    [JsonStringEnumMemberName("messages")]
    Messages,

    /// <summary>
    /// Arşivlenen konuşmalar.
    /// </summary>
    [JsonStringEnumMemberName("archived-messages")]
    ArchivedMessages,

    /// <summary>
    /// Kilitlenen konuşmalar.
    /// </summary>
    [JsonStringEnumMemberName("locked-messages")]
    LockedMessages,

    /// <summary>
    /// Satış temsilcisine aktarılan konuşmalar.
    /// </summary>
    [JsonStringEnumMemberName("escalated-messages")]
    EscalatedMessages,

    /// <summary>
    /// Test konuşmaları.
    /// </summary>
    [JsonStringEnumMemberName("test-messages")]
    TestMessages
}
