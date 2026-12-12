using System;

namespace OrderSms.Application.DTOs;

/// <summary>
/// Elle tarama. Sipariş numarası verilirse yalnız o sipariş şimdiki durumuyla değerlendirilir; verilmezse son taramadan
/// bu yana durumu değişen siparişler taranır (arka plan işinin yaptığının aynısı).
/// </summary>
public sealed record RunOrderSmsRequest(string? OrderNumber);

/// <summary>Bir şirketin tarama özeti.</summary>
/// <param name="SkippedCount">Durumunun açık metni olmayan, sipariş yaşı sınırını aşan ya da daha önce SMS'i açılmış siparişler.</param>
/// <param name="WaitingCount">Takip numarası beklenen siparişler.</param>
/// <param name="RetriedCount">Bu turda yeniden denenen kayıtlar.</param>
/// <param name="ErrorMessage">Tarama hiç yapılamadıysa (site hatası vb.) nedeni.</param>
public sealed record OrderSmsRunResult(
    Guid CompanyId,
    int OrderCount,
    int SentCount,
    int FailedCount,
    int SkippedCount,
    int WaitingCount,
    int RetriedCount,
    string? ErrorMessage);

/// <summary>Arka plan işinin tarayacağı şirket: uygulama açık, site ve SMS terminali şirkette açık.</summary>
/// <param name="LookbackHours">Şirketin geriye bakma süresi: tarama penceresi ve bildirim bundan eskiye gitmez.</param>
public sealed record OrderSmsDispatchTarget(
    Guid CompanyId,
    Guid SourceCompanyExtensionId,
    string SourceProviderCode,
    Guid SmsCompanyExtensionId,
    string SmsProviderCode,
    DateTime? ActivatedDate,
    int LookbackHours);

/// <summary>
/// Arka plan işinin (dbo.BackgroundJobs: ORDER_SMS_DISPATCH) varsayılanları; appsettings → OrderSmsDispatch.
/// Çalışma anındaki değerler panelden değiştirilebilen iş parametreleridir.
/// </summary>
public sealed class OrderSmsDispatchOptions
{
    public const string SectionName = "OrderSmsDispatch";

    /// <summary>İş ilk kayıtta açık mı (şirket bazında açma ayrıca E-Ticaret SMS ayarındadır).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>İşin çalışma aralığı (sn).</summary>
    public int PollSeconds { get; set; } = 120;

    /// <summary>Tarama penceresi bir önceki pencereyle bu kadar dakika örtüşür (sitedeki gecikmeli yazımlar kaçmasın).</summary>
    public int OverlapMinutes { get; set; } = 5;

    /// <summary>
    /// Ticimax bildirimi çalışan sitede (son 24 saatte bildirim geldi) tarama yalnız yedektir ve bu aralıkla (dk) yapılır;
    /// kaçan bildirimleri yakalar. Geriye bakma süresi şirket ayarındadır (OrderSmsSettings.LookbackHours).
    /// </summary>
    public int WebhookFallbackScanMinutes { get; set; } = 30;

    /// <summary>Bir şirkette bir turda okunacak en fazla sipariş.</summary>
    public int MaxOrdersPerRun { get; set; } = 500;

    /// <summary>Başarısız SMS en fazla bu kadar denenir.</summary>
    public int MaxTryCount { get; set; } = 3;

    /// <summary>Başarısız SMS'in yeniden denenmesi için beklenen süre (dk).</summary>
    public int RetryDelayMinutes { get; set; } = 10;

    /// <summary>Takip numarası en fazla bu kadar saat beklenir; dolunca kayıt başarısız olur.</summary>
    public int TrackingWaitHours { get; set; } = 12;
}
