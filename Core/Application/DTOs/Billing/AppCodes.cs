#nullable enable

namespace Application.DTOs.Billing;

/// <summary>Lisansı satılan uygulamaların kodları (dbo.Applications, dbo.PlanApps.AppCode); client'taki APP_DEFINITIONS ile aynıdır.</summary>
public static class AppCodes
{
    public const string AiChat = "AI_CHAT";
    public const string CartReminder = "CART_REMINDER";
    public const string MarketplaceQuestions = "MARKETPLACE_QUESTIONS";
    public const string OrderSms = "ORDER_SMS";
    public const string OrderTracking = "ORDER_TRACKING";
    public const string SmartAlerts = "SMART_ALERTS";
    public const string SocialAssistant = "SOCIAL_ASSISTANT";
    public const string StorefrontAssistant = "STOREFRONT_ASSISTANT";

    /// <summary>Uygulama AI kredisi harcıyor mu; harcamıyorsa müşteriye kredi gösterilmez, satılmaz.</summary>
    public static bool UsesAi(string appCode) => appCode is AiChat or MarketplaceQuestions or StorefrontAssistant or SocialAssistant;

    /// <summary>Uygulamanın müşteriye görünen adı; kod bilinmiyorsa null.</summary>
    public static string? NameOf(string? appCode) => appCode switch
    {
        AiChat => "AI Sohbet",
        CartReminder => "Sepet Hatırlatma",
        MarketplaceQuestions => "Soru & Cevap Merkezi",
        OrderSms => "E-Ticaret SMS",
        OrderTracking => "Sipariş Takip & İade",
        SmartAlerts => "Akıllı Uyarılar",
        SocialAssistant => "Sosyal Medya AI Asistanı",
        StorefrontAssistant => "Web Sitesi AI Asistanı",
        _ => null
    };
}
