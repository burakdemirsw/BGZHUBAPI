namespace Extension.Application.DTOs.MarketplaceQuestions;

/// <summary>
/// appsettings.json → MarketplaceQuestionSync. Yalnızca ilk kurulum değerleridir: iş dbo.BackgroundJobs'ta
/// (MARKETPLACE_QUESTION_SYNC) ilk kez açılırken bu değerler yazılır, sonrasında kaynak SQL'dir.
/// Enabled / PollSeconds / MaxParallelTargets iş satırının IsEnabled / IntervalSeconds / MaxParallelism kolonlarına,
/// diğerleri aynı adla dbo.BackgroundJobSettings'e gider. Şirket bazındaki açık/kapalı ve aralık
/// dbo.MarketplaceQuestionSyncStates'tedir.
/// </summary>
public sealed class MarketplaceQuestionSyncOptions
{
    public const string SectionName = "MarketplaceQuestionSync";

    /// <summary>İş açık mı (ilk değer; sonrası BackgroundJobs.IsEnabled).</summary>
    public bool Enabled { get; set; }

    /// <summary>Zamanı gelen şirketlerin arandığı tur aralığı, saniye (ilk değer; sonrası BackgroundJobs.IntervalSeconds).</summary>
    public int PollSeconds { get; set; } = 60;

    /// <summary>Aynı anda taranan şirket + pazaryeri sayısı (ilk değer; sonrası BackgroundJobs.MaxParallelism).</summary>
    public int MaxParallelTargets { get; set; } = 4;

    /// <summary>Bir turda alınan en fazla hedef sayısı.</summary>
    public int MaxTargetsPerPoll { get; set; } = 50;

    /// <summary>Şirket senkron durumu ilk açılırken kullanılan çalışma aralığı (dakika).</summary>
    public int DefaultIntervalMinutes { get; set; } = 15;

    /// <summary>İlk taramada ve açık soruların yeniden taranmasında geriye bakılan en uzun süre (gün).</summary>
    public int InitialLookbackDays { get; set; } = 14;

    /// <summary>Pencere başı kaldığı yerden bu kadar geriden başlar; sınırda kalan sorular kaçmaz.</summary>
    public int OverlapMinutes { get; set; } = 60;

    /// <summary>
    /// Pencereyi soru tarihine uygulayan pazaryerlerinde (Trendyol, Beymen) açık kalan soruların durumu (pazaryeri panelinden
    /// cevaplanan, kapanan) bu aralıkla en eski açık sorudan itibaren yeniden okunur (dakika); öteki turlar kaldığı yerden devam eder.
    /// </summary>
    public int OpenQuestionRefreshMinutes { get; set; } = 60;

    /// <summary>Tek taramada işlenen en fazla soru; aşılırsa kaldığı yer son işlenen sorunun tarihi olur.</summary>
    public int MaxQuestionsPerRun { get; set; } = 1000;

    /// <summary>Şirket hedefinin (ve işin) kilidi bu süre sonunda düşer; çöken örnek kilitli bırakmaz.</summary>
    public int LockMinutes { get; set; } = 10;

    /// <summary>
    /// Şirketlerin soruları, otomatik cevaplama kapalıyken de senkron işiyle çekilsin mi. Otomatik cevaplaması açık
    /// şirketin sorularını otomatik cevaplama işi ayrıca çeker (SyncBeforeAnswer). Elle tetiklenen senkron (sync ucu) bu
    /// ayardan bağımsızdır.
    /// </summary>
    public bool IsCompanySyncEnabled { get; set; } = true;
}
