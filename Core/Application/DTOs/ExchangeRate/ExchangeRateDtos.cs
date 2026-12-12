using System;

namespace Application.DTOs.ExchangeRate;

/// <summary>dbo.ExchangeRates.Source değerleri.</summary>
public static class ExchangeRateSources
{
    /// <summary>Türkiye Cumhuriyet Merkez Bankası gösterge niteliğindeki kurlar (kurlar/today.xml).</summary>
    public const string Tcmb = "TCMB";
}

/// <summary>ISO para birimi kodları.</summary>
public static class CurrencyCodes
{
    public const string Usd = "USD";
    public const string Try = "TRY";

    /// <summary>
    /// Yerel para birimi: kurlar ve AI maliyetinin karşılığı bu para birimiyle tutulur (ExchangeRates.LocalCurrencyCode,
    /// AiRequestLogs.LocalCurrencyCode). TCMB kurları TL karşılığıdır.
    /// </summary>
    public const string LocalCurrencyCode = Try;
}

/// <summary>
/// appsettings.json → ExchangeRates. Enabled / PollSeconds / LockMinutes yalnız ilk kurulum değeridir: iş
/// dbo.BackgroundJobs'ta (EXCHANGE_RATE_SYNC) ilk kez açılırken yazılır, sonrasında kaynak SQL'dir.
/// </summary>
public sealed class ExchangeRateOptions
{
    public const string SectionName = "ExchangeRates";

    /// <summary>İş açık mı (ilk değer; sonrası BackgroundJobs.IsEnabled).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Çekme aralığı, saniye (ilk değer; sonrası BackgroundJobs.IntervalSeconds). Varsayılan saatte bir.</summary>
    public int PollSeconds { get; set; } = 3600;

    /// <summary>İşin kilidi bu süre sonunda düşer.</summary>
    public int LockMinutes { get; set; } = 10;

    /// <summary>Güncel bülten adresi.</summary>
    public string TodayUrl { get; set; } = "https://www.tcmb.gov.tr/kurlar/today.xml";

    /// <summary>Geçmiş bülten adresi; {0} bülten tarihidir (ör. kurlar/202612/11122026.xml).</summary>
    public string HistoryUrlFormat { get; set; } = "https://www.tcmb.gov.tr/kurlar/{0:yyyyMM}/{0:ddMMyyyy}.xml";

    /// <summary>
    /// Çekilen para birimleri, virgülle (bültendeki diğerleri yazılmaz). İşin parametresidir (Arka Plan Servisleri'nden
    /// değiştirilir); AI maliyeti için USD her zaman çekilir.
    /// </summary>
    public string Currencies { get; set; } = "USD,EUR,GBP";

    /// <summary>Bir çalışmada yerel para maliyeti doldurulan en fazla AI logu.</summary>
    public int MaxBackfillRows { get; set; } = 5000;

    /// <summary>Bir çalışmada kaynaktan çekilen en fazla geçmiş bülten (tatil / hafta sonu için geriye gidilen günler dahil).</summary>
    public int MaxHistoryFetchesPerRun { get; set; } = 60;

    /// <summary>Kaynağa istek zaman aşımı, saniye.</summary>
    public int TimeoutSeconds { get; set; } = 20;
}

/// <summary>Bir para biriminin bir bültendeki yerel para (LocalCurrencyCode) karşılığı.</summary>
public sealed record ExchangeRateResponse(
    Guid Id,
    string Source,
    string CurrencyCode,
    string LocalCurrencyCode,
    DateOnly RateDate,
    string? BulletinNo,
    decimal ForexBuying,
    decimal ForexSelling,
    decimal? BanknoteBuying,
    decimal? BanknoteSelling,
    DateTime LastFetchedDate);

/// <summary>
/// GET api/exchange-rates süzgeci. Tarihler bülten tarihidir; ikisi de boşsa son <see cref="DefaultDays"/> gün, aralık
/// en fazla <see cref="MaxDays"/> gün. CurrencyCode boşsa bütün dövizler.
/// </summary>
public sealed record ExchangeRateListRequest(
    string? CurrencyCode,
    DateOnly? StartDate,
    DateOnly? EndDate)
{
    public const int DefaultDays = 30;
    public const int MaxDays = 366;
}
