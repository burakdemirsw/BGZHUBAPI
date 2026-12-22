#nullable enable

using System;

namespace Application.DTOs.Mailing;

/// <summary>Mailin türü. Duyuru ve tanıtım, listeden çıkana gitmez; hesap maili herkese gider.</summary>
public static class MailCategories
{
    public const string Account = "ACCOUNT";
    public const string Announcement = "ANNOUNCEMENT";
    public const string Marketing = "MARKETING";

    public static bool IsValid(string? category) => category is Account or Announcement or Marketing;

    public static bool CanUnsubscribe(string category) => category != Account;
}

/// <summary>dbo.MailCampaigns.AudienceCode: mailin gideceği şirketler.</summary>
public static class MailAudiences
{
    public const string All = "ALL";
    public const string Active = "ACTIVE";
    public const string Trial = "TRIAL";
    public const string Ended = "ENDED";
    public const string NoPlan = "NO_PLAN";
    public const string Plan = "PLAN";
    public const string Selected = "SELECTED";
}

/// <summary>dbo.MailCampaigns.Status</summary>
public static class MailCampaignStatuses
{
    public const string Draft = "DRAFT";
    public const string Scheduled = "SCHEDULED";
    public const string Sending = "SENDING";
    public const string Sent = "SENT";
    public const string Cancelled = "CANCELLED";
}

/// <summary>dbo.MailDeliveries.Status. SKIPPED: kişi bu arada listeden çıktı ya da toplu gönderim durduruldu.</summary>
public static class MailDeliveryStatuses
{
    public const string Pending = "PENDING";
    public const string Sending = "SENDING";
    public const string Sent = "SENT";
    public const string Failed = "FAILED";
    public const string Skipped = "SKIPPED";
}

/// <summary>Hazır şablonların kodları (metinleri MailTemplateCatalog'da).</summary>
public static class MailTemplateCodes
{
    public const string Welcome = "WELCOME";
    public const string UserAdded = "USER_ADDED";
    public const string PasswordChanged = "PASSWORD_CHANGED";

    /// <summary>Hesaba art arda yanlış şifre girildi, giriş bekletildi (sayaç sıfırlanana kadar bir kez).</summary>
    public const string LoginAttemptsExceeded = "LOGIN_ATTEMPTS_EXCEEDED";
    public const string SetupCompleted = "SETUP_COMPLETED";
    public const string AutomationCreated = "AUTOMATION_CREATED";

    /// <summary>Uygulama bildiriminin maili; bütün bildirim tiplerinde ortaktır.</summary>
    public const string AppNotification = "APP_NOTIFICATION";

    public const string TrialStarted = "TRIAL_STARTED";
    public const string TrialExpiring = "TRIAL_EXPIRING";
    public const string SubscriptionStarted = "SUBSCRIPTION_STARTED";
    public const string SubscriptionChanged = "SUBSCRIPTION_CHANGED";
    public const string SubscriptionRenewed = "SUBSCRIPTION_RENEWED";
    public const string SubscriptionExpiring = "SUBSCRIPTION_EXPIRING";
    public const string SubscriptionExpired = "SUBSCRIPTION_EXPIRED";
    public const string SubscriptionCancelled = "SUBSCRIPTION_CANCELLED";
    public const string PaymentReceived = "PAYMENT_RECEIVED";
    public const string PaymentFailed = "PAYMENT_FAILED";
    public const string BankTransferRejected = "BANK_TRANSFER_REJECTED";
    public const string AutoRenewNotice = "AUTO_RENEW_NOTICE";
    public const string AutoRenewFailed = "AUTO_RENEW_FAILED";
    public const string AutoRenewStopped = "AUTO_RENEW_STOPPED";
    public const string AiCreditLoaded = "AI_CREDIT_LOADED";
    public const string AiCreditLow = "AI_CREDIT_LOW";
    public const string AiCreditExhausted = "AI_CREDIT_EXHAUSTED";

    public const string NewFeature = "NEW_FEATURE";
    public const string Maintenance = "MAINTENANCE";
    public const string Promotion = "PROMOTION";
    public const string Discount = "DISCOUNT";
    public const string WinBack = "WIN_BACK";
}

/// <summary>Mail metnindeki {{…}} alanları.</summary>
public static class MailVariables
{
    public const string UserName = "UserName";
    public const string CompanyName = "CompanyName";
    public const string PlanName = "PlanName";
    public const string PreviousPlanName = "PreviousPlanName";
    public const string StartDate = "StartDate";
    public const string EndDate = "EndDate";
    public const string DaysLeft = "DaysLeft";
    public const string CancelDate = "CancelDate";
    public const string PaymentDescription = "PaymentDescription";
    public const string PaymentAmount = "PaymentAmount";
    public const string PaymentMethod = "PaymentMethod";
    public const string PaymentDate = "PaymentDate";
    public const string FailureReason = "FailureReason";
    public const string ChargeDate = "ChargeDate";
    public const string CardLast4 = "CardLast4";
    public const string LoadedCredits = "LoadedCredits";
    public const string RemainingCredits = "RemainingCredits";
    public const string Email = "Email";
    public const string TrialEndDate = "TrialEndDate";
    public const string ChangeDate = "ChangeDate";
    public const string AttemptDate = "AttemptDate";
    public const string WaitTime = "WaitTime";
    public const string AppName = "AppName";
    public const string AutomationName = "AutomationName";
    public const string AutomationTrigger = "AutomationTrigger";
    public const string AutomationSummary = "AutomationSummary";
    public const string AutomationStatus = "AutomationStatus";
    public const string NotificationTitle = "NotificationTitle";
    public const string NotificationText = "NotificationText";
}

/// <summary>Mail gönderimi ayarları (appsettings "Mailing"); gönderim sınırları Arka Plan Servisleri'nden değişir.</summary>
public sealed class MailingOptions
{
    public const string SectionName = "Mailing";

    public string SenderName { get; set; } = "BGZHUB";

    /// <summary>Maildeki bağlantıların açılacağı panel; boşsa ClientApp adresi.</summary>
    public string PanelUrl { get; set; } = string.Empty;

    /// <summary>Her mailin altında yazan gönderen bilgisi (şirket unvanı, adres, iletişim).</summary>
    public string SenderInfo { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;
    public int PollSeconds { get; set; } = 60;
    public int BatchSize { get; set; } = 30;

    /// <summary>Son 24 saatte bu kadar mail gittiyse toplu mail bekler; hesap mailleri beklemez.</summary>
    public int DailyLimit { get; set; } = 400;

    /// <summary>
    /// Bir şirkete 24 saatte yazılan en çok uygulama bildirimi maili. Bütün mailler tek hesaptan çıkar: yoğun bir şirketin
    /// bildirimleri ödeme ve kayıt maillerini bekletmesin.
    /// </summary>
    public int NotificationDailyLimit { get; set; } = 200;
}

/// <summary>Abonelik hatırlatmaları (appsettings "SubscriptionMail"). Müşteriye mail başlattığı için ilk kurulumda kapalıdır.</summary>
public sealed class SubscriptionMailOptions
{
    public const string SectionName = "SubscriptionMail";

    public bool Enabled { get; set; }
    public int PollSeconds { get; set; } = 3600;

    /// <summary>Bitişe kaç gün kala hatırlatılacağı, virgülle.</summary>
    public string ReminderDays { get; set; } = "7,1";
}
