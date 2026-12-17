namespace Extension.Application.DTOs.Instagram;

/// <summary>
/// appsettings → "InstagramPoll": Instagram mesajlarının Graph API'den okunması (INSTAGRAM_MESSAGE_POLL). Yalnız ilk kurulum
/// değerleridir: iş dbo.BackgroundJobs'ta ilk kez açılırken yazılır, sonrasında kaynak SQL'dir (Yönetim → Servisler).
/// Meta uygulaması geliştirme modundayken webhook gelmediği için açıldı; uygulama yayına alınıp webhook gelince kapatılır.
/// </summary>
public sealed class InstagramPollOptions
{
    public const string SectionName = "InstagramPoll";

    /// <summary>İş açık mı (ilk değer; sonrası BackgroundJobs.IsEnabled).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Okuma aralığı, saniye (ilk değer; sonrası BackgroundJobs.IntervalSeconds).</summary>
    public int PollSeconds { get; set; } = 30;

    /// <summary>İşin kilidi bu süre sonunda düşer.</summary>
    public int LockMinutes { get; set; } = 5;

    /// <summary>Bir okumada bakılan en fazla yazışma (en son değişenler).</summary>
    public int MaxThreadsPerRun { get; set; } = 25;

    /// <summary>Değişen yazışmanın okunan en fazla son mesajı.</summary>
    public int MessagesPerThread { get; set; } = 20;

    /// <summary>Hesap için ilk okumada geriye bakılan süre (dakika); daha eski mesajlar alınmaz.</summary>
    public int InitialLookbackMinutes { get; set; } = 60;

    /// <summary>Her okuma kalınan yerden bu kadar geriden başlar; sınırdaki mesaj kaçmaz (aynı mesaj ikinci kez yazılmaz).</summary>
    public int OverlapMinutes { get; set; } = 5;
}
