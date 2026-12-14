using System;

namespace OrderSms.Application.DTOs;

/// <summary>
/// Elle tarama. Sipariş numarası verilirse yalnız o sipariş şimdiki durumuyla değerlendirilir; verilmezse son elle
/// taramadan bu yana durumu değişen siparişler taranır (kaçan bildirimleri yakalamak için).
/// </summary>
public sealed record RunOrderSmsRequest(string? OrderNumber);

/// <summary>Bir şirketin tarama özeti.</summary>
/// <param name="SkippedCount">Durumunun açık metni olmayan, kaynağında (ör. pazaryeri) SMS kapalı olan, sipariş yaşı sınırını aşan ya da daha önce SMS'i açılmış siparişler.</param>
/// <param name="WaitingCount">Takip numarası beklenen siparişler.</param>
/// <param name="RetriedCount">Bu turda yeniden denenen kayıtlar.</param>
/// <param name="HeldCount">Sessiz saat bitince gönderilmek üzere bekletilen SMS'ler.</param>
/// <param name="ErrorMessage">Tarama hiç yapılamadıysa (site hatası vb.) nedeni.</param>
public sealed record OrderSmsRunResult(
    Guid CompanyId,
    int OrderCount,
    int SentCount,
    int FailedCount,
    int SkippedCount,
    int WaitingCount,
    int RetriedCount,
    string? ErrorMessage,
    int HeldCount = 0);

/// <summary>SMS gönderilecek şirket: uygulama açık, site ve SMS terminali şirkette açık.</summary>
/// <param name="LookbackHours">Şirketin geriye bakma süresi: tarama penceresi ve bildirim bundan eskiye gitmez.</param>
/// <param name="QuietHours">SMS'in bekletileceği saatler (Türkiye saati); şirket açmadıysa null.</param>
public sealed record OrderSmsDispatchTarget(
    Guid CompanyId,
    Guid SourceCompanyExtensionId,
    string SourceProviderCode,
    Guid SmsCompanyExtensionId,
    string SmsProviderCode,
    DateTime? ActivatedDate,
    int LookbackHours,
    OrderSmsQuietHours? QuietHours = null);

/// <summary>
/// Gönderim akışının ayarları; appsettings → OrderSmsDispatch (bölüm yoksa buradaki varsayılanlar). SMS sitenin
/// bildirimiyle (webhook) gider; zamanlanmış iş (dbo.BackgroundJobs) yoktur.
/// </summary>
public sealed class OrderSmsDispatchOptions
{
    public const string SectionName = "OrderSmsDispatch";

    /// <summary>
    /// Takip turunun aralığı (sn, en az 30): sessiz saati biten SMS'ler, kuyruğun kaçırdığı / başarısız bildirimler,
    /// başarısız SMS'ler ve takip numarası bekleyen kayıtlar bu aralıkla yeniden ele alınır. Sipariş taraması yapılmaz.
    /// </summary>
    public int FollowUpSeconds { get; set; } = 120;

    /// <summary>Elle taramanın penceresi bir önceki pencereyle bu kadar dakika örtüşür (sitedeki gecikmeli yazımlar kaçmasın).</summary>
    public int OverlapMinutes { get; set; } = 5;

    /// <summary>Elle taramada bir seferde okunacak en fazla sipariş.</summary>
    public int MaxOrdersPerRun { get; set; } = 500;

    /// <summary>Başarısız SMS en fazla bu kadar denenir.</summary>
    public int MaxTryCount { get; set; } = 3;

    /// <summary>Başarısız SMS'in yeniden denenmesi için beklenen süre (dk).</summary>
    public int RetryDelayMinutes { get; set; } = 10;

    /// <summary>Takip numarası en fazla bu kadar saat beklenir; dolunca kayıt başarısız olur.</summary>
    public int TrackingWaitHours { get; set; } = 12;
}
