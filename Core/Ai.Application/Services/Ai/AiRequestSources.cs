namespace Ai.Application.Services;

/// <summary>
/// AiRequestLogs.Source değerleri: AI isteğini başlatan ekran / iş. Yeni bir AI kullanımı eklenince buraya kod eklenir;
/// değerler veritabanına yazıldığı için var olanlar değiştirilmez.
/// </summary>
public static class AiRequestSources
{
    /// <summary>AI Sohbet ekranı (Conversations reply / reply-async).</summary>
    public const string AiChat = "ai-chat";

    /// <summary>Soru &amp; Cevap Merkezi: kullanıcının istediği AI taslak cevabı.</summary>
    public const string MarketplaceQuestionDraft = "mq-draft";

    /// <summary>Soru &amp; Cevap Merkezi: arka planda otomatik cevaplama.</summary>
    public const string MarketplaceQuestionAutoAnswer = "mq-auto-answer";

    /// <summary>Soru &amp; Cevap Merkezi: Test Alanı.</summary>
    public const string MarketplaceQuestionTest = "mq-test";

    /// <summary>Soru &amp; Cevap Merkezi: geçmiş cevaplardan bilgi kaynağı önerisi üretme.</summary>
    public const string MarketplaceQuestionKnowledge = "mq-knowledge";

    /// <summary>Site chatbotu: e-ticaret sitesindeki ziyaretçiye verilen cevap (SourceRecordId: sohbet oturumu).</summary>
    public const string StorefrontChat = "storefront-chat";
}
