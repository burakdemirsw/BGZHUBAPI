namespace Extension.Application.DTOs.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap Merkezi'nin telefon bildirimi tipleri (dbo.PushNotificationTypes.Code). Tipler
/// MarketplaceQuestionPushNotificationTypeProvider'da tanımlıdır; şirket Bildirim Ayarları'ndan aç / kapatır.
/// </summary>
public static class MarketplaceQuestionPushTypes
{
    /// <summary>Uygulama Tanımları'ndaki uygulama kodu.</summary>
    public const string AppCode = "MARKETPLACE_QUESTIONS";

    /// <summary>Bildirimi alacak kullanıcının rolünde olması gereken menü.</summary>
    public const string MenuUrl = "/marketplace-questions";

    /// <summary>Pazaryerinden yeni soru geldi.</summary>
    public const string NewQuestion = "MQ_NEW_QUESTION";

    /// <summary>Otomatik cevaplama cevabı pazaryerine gönderdi.</summary>
    public const string AiAnswered = "MQ_AI_ANSWERED";

    /// <summary>Otomatik cevaplama cevabı göndermedi, kontrol bekliyor.</summary>
    public const string AiHeld = "MQ_AI_HELD";

    /// <summary>Cevaplanmamış sorunun süresi dolmak üzere.</summary>
    public const string Deadline = "MQ_DEADLINE";
}

/// <summary>
/// appsettings.json → MarketplaceQuestionDeadlinePush. Yalnızca ilk kurulum değerleridir: iş dbo.BackgroundJobs'ta
/// (MARKETPLACE_QUESTION_DEADLINE_PUSH) ilk kez açılırken yazılır, sonrasında kaynak SQL'dir. Kaç saat kala bildirim
/// gideceği şirketin Bildirim Ayarları'ndadır.
/// </summary>
public sealed class MarketplaceQuestionDeadlinePushOptions
{
    public const string SectionName = "MarketplaceQuestionDeadlinePush";

    /// <summary>İş açık mı (ilk değer; sonrası BackgroundJobs.IsEnabled).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Tur aralığı, saniye (ilk değer; sonrası BackgroundJobs.IntervalSeconds).</summary>
    public int PollSeconds { get; set; } = 900;

    /// <summary>İşin kilidi bu süre sonunda düşer.</summary>
    public int LockMinutes { get; set; } = 10;
}
