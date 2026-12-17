using Ai.Application.DTOs.KnowledgeBase;

namespace Ai.Application.Services;

/// <summary>
/// AiRequestLogs.Source değerleri: AI isteğini başlatan ekran / iş. Yeni bir AI kullanımı eklenince buraya kod eklenir;
/// değerler veritabanına yazıldığı için var olanlar değiştirilmez.
/// </summary>
public static class AiRequestSources
{
    /// <summary>AI Sohbet ekranı (Conversations reply / reply-async).</summary>
    public const string AiChat = "ai-chat";

    /// <summary>AI Sohbet: sohbete eklenen dosyayı (Excel, Word …) düzenletme.</summary>
    public const string AiChatFile = "ai-chat-file";

    /// <summary>AI Sohbet'te sesli sohbet: konuşulan soruyu yazıya dökme.</summary>
    public const string AiChatVoice = "ai-chat-voice";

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

    /// <summary>E-Ticaret AI Asistanı: seçilen sohbetlerden Bilgi Bankası önerisi çıkarma.</summary>
    public const string StorefrontKnowledge = "storefront-knowledge";

    /// <summary>E-Ticaret AI Asistanı: mağazanın sitesinden Bilgi Bankası kaydı hazırlama.</summary>
    public const string StorefrontSiteKnowledge = "storefront-site";

    /// <summary>E-Ticaret AI Asistanı: sohbetteki sesli mesajı yazıya dökme (SourceRecordId: sohbet oturumu).</summary>
    public const string StorefrontVoice = "storefront-voice";

    /// <summary>E-Ticaret AI Asistanı: ürünün müşteride nasıl duracağını gösteren tahmini görsel (SourceRecordId: sohbet oturumu).</summary>
    public const string StorefrontTryOn = "storefront-try-on";

    /// <summary>Uygulaması bilinmeyen (eski ya da boş kaynaklı) isteklerin rapordaki kodu.</summary>
    public const string OtherAppCode = "OTHER";

    /// <summary>
    /// Kaynağın ait olduğu uygulamanın kodu (KnowledgeBaseApps). Yeni kaynak eklenince buraya da yazılır; yazılmazsa
    /// kullanım raporunda "Diğer" altında görünür.
    /// </summary>
    public static string AppCodeOf(string? source) => source switch
    {
        AiChat or AiChatFile or AiChatVoice => KnowledgeBaseApps.AiChat,
        MarketplaceQuestionDraft or MarketplaceQuestionAutoAnswer or MarketplaceQuestionTest or MarketplaceQuestionKnowledge
            => KnowledgeBaseApps.MarketplaceQuestions,
        StorefrontChat or StorefrontKnowledge or StorefrontSiteKnowledge or StorefrontVoice or StorefrontTryOn => KnowledgeBaseApps.StorefrontAssistant,
        _ => OtherAppCode,
    };
}
