using System;
using System.Collections.Generic;
using System.Globalization;

namespace Application.DTOs.BackgroundJobs;

/// <summary>dbo.BackgroundJobs.Code değerleri.</summary>
public static class BackgroundJobCodes
{
    public const string MarketplaceQuestionSync = "MARKETPLACE_QUESTION_SYNC";
    public const string MarketplaceQuestionAutoAnswer = "MARKETPLACE_QUESTION_AUTO_ANSWER";
    public const string MarketplaceQuestionDeadlinePush = "MARKETPLACE_QUESTION_DEADLINE_PUSH";
    public const string WmsOrderSync = "WMS_ORDER_SYNC";
    public const string WmsItemSync = "WMS_ITEM_SYNC";
    public const string ExchangeRateSync = "EXCHANGE_RATE_SYNC";
    public const string StorefrontCatalogSync = "STOREFRONT_CATALOG_SYNC";
    public const string StorefrontImageIndex = "STOREFRONT_IMAGE_INDEX";
    public const string StorefrontPriceAlert = "STOREFRONT_PRICE_ALERT";
    public const string StorefrontTransferFollowUp = "STOREFRONT_TRANSFER_FOLLOW_UP";
    public const string StorefrontCartReminder = "STOREFRONT_CART_REMINDER";
    public const string StorefrontProductPairs = "STOREFRONT_PRODUCT_PAIRS";
    public const string StorefrontOperatorWait = "STOREFRONT_OPERATOR_WAIT";
    public const string StorefrontOrderMatch = "STOREFRONT_ORDER_MATCH";
    public const string CartReminderDispatch = "CART_REMINDER_DISPATCH";
    public const string AiReportMail = "AI_REPORT_MAIL";
    public const string InboxSync = "INBOX_SYNC";
    public const string MailDispatch = "MAIL_DISPATCH";
    public const string SubscriptionMail = "SUBSCRIPTION_MAIL";

    /// <summary>Otomatik yenilemesi açık lisansları bitişinden önce kayıtlı karttan yeniler.</summary>
    public const string SubscriptionAutoRenew = "SUBSCRIPTION_AUTO_RENEW";
    public const string AppLogCleanup = "APP_LOG_CLEANUP";

    /// <summary>
    /// Instagram mesajlarını Graph API'den okur. Meta uygulaması geliştirme modundayken webhook gelmediği için açıldı;
    /// uygulama yayına alınıp webhook gelince kapatılır.
    /// </summary>
    public const string InstagramMessagePoll = "INSTAGRAM_MESSAGE_POLL";

    /// <summary>Sosyal Medya AI Asistanı: cevap bekleyen Instagram (ileride WhatsApp) mesajlarına AI cevabı yazar.</summary>
    public const string SocialAssistantReply = "SOCIAL_ASSISTANT_REPLY";

    /// <summary>
    /// İşin ait olduğu uygulamanın kodu (<see cref="BackgroundJobApps"/>). Yeni iş eklenince buraya da yazılır;
    /// yazılmazsa null döner ve Arka Plan Servisleri ekranında uygulaması boş görünür.
    /// </summary>
    public static string? AppCodeOf(string? code) => code switch
    {
        MarketplaceQuestionSync or MarketplaceQuestionAutoAnswer or MarketplaceQuestionDeadlinePush => BackgroundJobApps.MarketplaceQuestions,
        StorefrontCatalogSync or StorefrontImageIndex
            or StorefrontPriceAlert or StorefrontTransferFollowUp or StorefrontCartReminder or StorefrontProductPairs
            or StorefrontOperatorWait or StorefrontOrderMatch => BackgroundJobApps.StorefrontAssistant,
        InstagramMessagePoll or SocialAssistantReply => BackgroundJobApps.SocialAssistant,
        CartReminderDispatch => BackgroundJobApps.CartReminder,
        WmsOrderSync or WmsItemSync => BackgroundJobApps.Wms,
        AiReportMail => BackgroundJobApps.AiChat,
        ExchangeRateSync or InboxSync or MailDispatch or SubscriptionMail or SubscriptionAutoRenew or AppLogCleanup => BackgroundJobApps.Shared,
        _ => null,
    };
}

/// <summary>Arka plan işlerinin uygulama kodları; client'taki APP_DEFINITIONS (appCode) ile aynıdır.</summary>
public static class BackgroundJobApps
{
    public const string MarketplaceQuestions = "MARKETPLACE_QUESTIONS";
    public const string StorefrontAssistant = "STOREFRONT_ASSISTANT";
    public const string SocialAssistant = "SOCIAL_ASSISTANT";
    public const string CartReminder = "CART_REMINDER";
    public const string Wms = "WMS";
    public const string AiChat = "AI_CHAT";

    /// <summary>Tek bir uygulamaya ait olmayan, bütün uygulamaların kullandığı işler (ör. döviz kuru, Mesaj Merkezi eşitlemesi).</summary>
    public const string Shared = "SYSTEM";
}

/// <summary>BackgroundJobSettingDefinitions.DataType değerleri.</summary>
public static class BackgroundJobSettingDataTypes
{
    public const string Int = "int";
    public const string Decimal = "decimal";
    public const string Bool = "bool";
    public const string String = "string";
}

/// <summary>
/// İşin ilk kayıt değerleri. dbo.BackgroundJobs'ta satır yoksa bu değerlerle açılır (genelde appsettings'ten gelir);
/// satır varsa dokunulmaz, eksik parametre tanımları eklenir.
/// </summary>
public sealed record BackgroundJobDefinition(
    string Code,
    string Name,
    string Description,
    bool IsEnabled,
    int IntervalSeconds,
    int? MaxParallelism,
    int LockTimeoutSeconds,
    IReadOnlyList<BackgroundJobSettingSeed> Settings);

/// <summary>
/// İşin bir parametresinin tanımı. <see cref="Key"/> işin options property adıdır; <see cref="DefaultValue"/>
/// ilk kayıtta tanımın varsayılanı olarak yazılır (genelde appsettings değeri).
/// </summary>
public sealed record BackgroundJobSettingSeed(
    string Key,
    string DisplayName,
    string Description,
    string DataType,
    string? DefaultValue,
    string? MinValue = null,
    string? MaxValue = null)
{
    /// <summary>Tam sayı parametresi; değer ve sınırlar invariant biçimde yazılır.</summary>
    public static BackgroundJobSettingSeed Int(string key, string displayName, string description, int defaultValue, int minValue, int maxValue) =>
        new(key, displayName, description, BackgroundJobSettingDataTypes.Int,
            defaultValue.ToString(CultureInfo.InvariantCulture),
            minValue.ToString(CultureInfo.InvariantCulture),
            maxValue.ToString(CultureInfo.InvariantCulture));

    /// <summary>Açık/kapalı parametresi.</summary>
    public static BackgroundJobSettingSeed Bool(string key, string displayName, string description, bool defaultValue) =>
        new(key, displayName, description, BackgroundJobSettingDataTypes.Bool, defaultValue ? "true" : "false");
}

/// <summary>Kilidi alınmış çalışma. Ayarlar çalışma anında DB'den okunmuş değerlerdir.</summary>
public sealed record BackgroundJobLease(
    Guid JobId,
    string Code,
    int? MaxParallelism,
    DateTime StartedDate);

/// <summary>İşin durumu ve ayarları. <see cref="AppCode"/>: ait olduğu uygulama (<see cref="BackgroundJobCodes.AppCodeOf"/>).</summary>
public sealed record BackgroundJobResponse(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string? AppCode,
    bool IsEnabled,
    int IntervalSeconds,
    int? MaxParallelism,
    int LockTimeoutSeconds,
    DateTime NextRunDate,
    DateTime? LockedUntil,
    string? LockedBy,
    DateTime? LastRunStartDate,
    DateTime? LastRunEndDate,
    byte? LastRunStatus,
    string? LastErrorMessage,
    long? LastDurationMs,
    int? LastProcessedCount,
    List<BackgroundJobSettingResponse> Settings);

/// <summary>Parametre tanımı + değeri. <see cref="EffectiveValue"/> çalışma anında kullanılan değerdir (değer, yoksa varsayılan).</summary>
public sealed record BackgroundJobSettingResponse(
    Guid DefinitionId,
    string Key,
    string DisplayName,
    string? Description,
    string DataType,
    string InputType,
    bool IsRequired,
    string? DefaultValue,
    string? MinValue,
    string? MaxValue,
    int SortOrder,
    bool IsActive,
    string? Value,
    string? EffectiveValue);

/// <summary>İşi açar/kapatır, aralığını ve paralelliğini değiştirir. Boş alanlar değişmez.</summary>
public sealed record UpdateBackgroundJobRequest(
    bool? IsEnabled = null,
    int? IntervalSeconds = null,
    int? MaxParallelism = null,
    int? LockTimeoutSeconds = null);

/// <summary>Oturumdaki kullanıcının arka plan işlerini değiştirip değiştiremeyeceği (yalnız Sistem Yöneticisi).</summary>
public sealed record BackgroundJobAccessResponse(bool CanManage);

/// <summary>Parametrenin değerini yazar; tanımdaki tipe ve sınırlara göre doğrulanır. Boş değer varsayılana döner.</summary>
public sealed record UpsertBackgroundJobSettingRequest(string? Value);

/// <summary>
/// İşe yeni parametre tanımı ekler. <see cref="Key"/> işin options property adı olmalıdır; karşılığı olmayan anahtar
/// çalışma anında yok sayılır. <see cref="SortOrder"/> verilmezse sona eklenir.
/// </summary>
public sealed record CreateBackgroundJobSettingDefinitionRequest(
    string Key,
    string DataType,
    string? DisplayName = null,
    string? Description = null,
    string? DefaultValue = null,
    string? MinValue = null,
    string? MaxValue = null,
    bool IsRequired = false,
    int? SortOrder = null,
    bool IsActive = true);

/// <summary>Parametre tanımını günceller (görünen ad, açıklama, varsayılan, sınırlar, aktiflik). Boş alanlar değişmez.</summary>
public sealed record UpdateBackgroundJobSettingDefinitionRequest(
    string? DisplayName = null,
    string? Description = null,
    string? DefaultValue = null,
    string? MinValue = null,
    string? MaxValue = null,
    bool? IsRequired = null,
    int? SortOrder = null,
    bool? IsActive = null);
