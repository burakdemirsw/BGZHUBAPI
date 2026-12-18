namespace Storefront.Application.DTOs.SocialAssistant;

/// <summary>Sosyal Medya AI Asistanı'nın bildirim tipleri ve açtığı ekranlar.</summary>
public static class SocialAssistantPushTypes
{
    public const string AppCode = "SOCIAL_ASSISTANT";

    /// <summary>Müşteri yetkili istedi ya da asistan konuyu çözemedi; asistan o konuşmada durdu.</summary>
    public const string OperatorRequested = "SOCIAL_ASSISTANT_OPERATOR_REQUESTED";

    /// <summary>Sohbetler; konuşma ?id= ile açılır.</summary>
    public const string ConversationsUrl = "/conversations";

    public const string SettingsUrl = "/social-assistant/settings";

    /// <summary>
    /// Instagram (ileride WhatsApp) mesajlarını Sohbetler'de kimin göreceği bu gizli menünün rol eşleşmesinden okunur
    /// (Web Sitesi AI Asistanı'ndaki /storefront/conversations gibi).
    /// </summary>
    public const string ChannelMenuUrl = "/social-assistant/conversations";
}
