using System;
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

    /// <summary>Web Sitesi AI Asistanı: seçilen sohbetlerden Bilgi Bankası önerisi çıkarma.</summary>
    public const string StorefrontKnowledge = "storefront-knowledge";

    /// <summary>Web Sitesi AI Asistanı: mağazanın sitesinden Bilgi Bankası kaydı hazırlama.</summary>
    public const string StorefrontSiteKnowledge = "storefront-site";

    /// <summary>Web Sitesi AI Asistanı: sohbetteki sesli mesajı yazıya dökme (SourceRecordId: sohbet oturumu).</summary>
    public const string StorefrontVoice = "storefront-voice";

    /// <summary>Web Sitesi AI Asistanı: ürünün müşteride nasıl duracağını gösteren tahmini görsel (SourceRecordId: sohbet oturumu).</summary>
    public const string StorefrontTryOn = "storefront-try-on";

    /// <summary>Sosyal Medya AI Asistanı: Instagram'dan (ileride WhatsApp'tan) yazan müşteriye verilen cevap (SourceRecordId: yazışma).</summary>
    public const string SocialAssistantReply = "social-reply";

    /// <summary>Sosyal Medya AI Asistanı: müşterinin sesli mesajını yazıya dökme (SourceRecordId: yazışma).</summary>
    public const string SocialAssistantVoice = "social-voice";

    /// <summary>Sosyal Medya AI Asistanı: ürünün müşteride nasıl duracağını gösteren tahmini görsel (SourceRecordId: yazışma).</summary>
    public const string SocialAssistantTryOn = "social-try-on";

    /// <summary>Sosyal Medya AI Asistanı Bilgi Bankası: başlıktan kayıt metni yazdırma ("AI ile Yaz").</summary>
    public const string SocialAssistantKnowledgeDraft = "social-kb-draft";

    /// <summary>AI Sohbet Bilgi Bankası: başlıktan kayıt metni yazdırma ("AI ile Yaz").</summary>
    public const string AiChatKnowledgeDraft = "ai-chat-kb-draft";

    /// <summary>Soru &amp; Cevap Merkezi Bilgi Bankası: başlıktan kayıt metni yazdırma ("AI ile Yaz").</summary>
    public const string MarketplaceQuestionKnowledgeDraft = "mq-kb-draft";

    /// <summary>Web Sitesi AI Asistanı Bilgi Bankası: başlıktan kayıt metni yazdırma ("AI ile Yaz").</summary>
    public const string StorefrontKnowledgeDraft = "storefront-kb-draft";

    /// <summary>Bilgi Bankası'nda "AI ile Yaz" isteğinin uygulamaya göre kaynağı (KnowledgeBaseApps).</summary>
    public static string KnowledgeDraftOf(string appCode) => appCode switch
    {
        KnowledgeBaseApps.AiChat => AiChatKnowledgeDraft,
        KnowledgeBaseApps.MarketplaceQuestions => MarketplaceQuestionKnowledgeDraft,
        KnowledgeBaseApps.StorefrontAssistant => StorefrontKnowledgeDraft,
        KnowledgeBaseApps.SocialAssistant => SocialAssistantKnowledgeDraft,
        _ => throw new ArgumentOutOfRangeException(nameof(appCode), appCode, "Bilgi Bankası'nı kullanmayan uygulama."),
    };

    /// <summary>Uygulaması bilinmeyen (eski ya da boş kaynaklı) isteklerin rapordaki kodu.</summary>
    public const string OtherAppCode = "OTHER";

    /// <summary>
    /// Kaynağın ait olduğu uygulamanın kodu (KnowledgeBaseApps). Yeni kaynak eklenince buraya da yazılır; yazılmazsa
    /// kullanım raporunda "Diğer" altında görünür.
    /// </summary>
    public static string AppCodeOf(string? source) => source switch
    {
        AiChat or AiChatFile or AiChatVoice or AiChatKnowledgeDraft => KnowledgeBaseApps.AiChat,
        MarketplaceQuestionDraft or MarketplaceQuestionAutoAnswer or MarketplaceQuestionTest or MarketplaceQuestionKnowledge
            or MarketplaceQuestionKnowledgeDraft => KnowledgeBaseApps.MarketplaceQuestions,
        StorefrontChat or StorefrontKnowledge or StorefrontSiteKnowledge or StorefrontVoice or StorefrontTryOn
            or StorefrontKnowledgeDraft => KnowledgeBaseApps.StorefrontAssistant,
        SocialAssistantReply or SocialAssistantVoice or SocialAssistantTryOn or SocialAssistantKnowledgeDraft => KnowledgeBaseApps.SocialAssistant,
        _ => OtherAppCode,
    };
}
