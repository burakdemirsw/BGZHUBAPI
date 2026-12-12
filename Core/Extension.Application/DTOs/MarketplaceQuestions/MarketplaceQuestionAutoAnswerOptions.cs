namespace Extension.Application.DTOs.MarketplaceQuestions;

/// <summary>
/// appsettings.json → MarketplaceQuestionAutoAnswer. Yalnızca ilk kurulum değerleridir: iş dbo.BackgroundJobs'ta
/// (MARKETPLACE_QUESTION_AUTO_ANSWER) ilk kez açılırken bu değerler yazılır, sonrasında kaynak SQL'dir.
/// Enabled / PollSeconds / MaxParallelCompanies iş satırının IsEnabled / IntervalSeconds / MaxParallelism kolonlarına,
/// diğerleri aynı adla dbo.BackgroundJobSettings'e gider. Şirket bazındaki açık/kapalı
/// dbo.MarketplaceQuestionAiSettings.IsAutoAnswerEnabled'dadır (varsayılan kapalı).
/// </summary>
public sealed class MarketplaceQuestionAutoAnswerOptions
{
    public const string SectionName = "MarketplaceQuestionAutoAnswer";

    /// <summary>İş açık mı (ilk değer; sonrası BackgroundJobs.IsEnabled). Şirket ayarı ayrıca açılmadıkça hiçbir soru cevaplanmaz.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Tur aralığı, saniye (ilk değer; sonrası BackgroundJobs.IntervalSeconds).</summary>
    public int PollSeconds { get; set; } = 300;

    /// <summary>Aynı anda işlenen şirket sayısı (ilk değer; sonrası BackgroundJobs.MaxParallelism).</summary>
    public int MaxParallelCompanies { get; set; } = 2;

    /// <summary>Bir turda şirket başına işlenen en fazla soru; cevap süresi en yakın olanlar önce.</summary>
    public int MaxQuestionsPerCompany { get; set; } = 20;

    /// <summary>Cevaplamadan önce şirketin soruları pazaryerinden çekilsin mi (yeni sorular senkron aralığını beklemez).</summary>
    public bool SyncBeforeAnswer { get; set; } = true;

    /// <summary>İşin kilidi bu süre sonunda düşer; çöken örnek kilitli bırakmaz.</summary>
    public int LockMinutes { get; set; } = 15;
}
