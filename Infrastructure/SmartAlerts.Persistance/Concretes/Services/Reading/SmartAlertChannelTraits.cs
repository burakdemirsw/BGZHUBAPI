using System;
using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Domain.Constants;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>Kanalın tarihleri hangi saatle verdiği / beklediği.</summary>
internal enum SmartAlertClock
{
    Utc,

    /// <summary>Saat dilimi yazılmamış Türkiye saati.</summary>
    Turkey,

    /// <summary>UTC diye işaretlenmiş ama Türkiye saati olan tarih (Trendyol orderDate).</summary>
    TurkeyMarkedAsUtc
}

/// <summary>
/// Satış kanalının okuma farkları. Yeni kanal = buraya kayıt (sipariş okuyucusu IWmsOrderSourceAdapter'da hazır olmalıdır).
/// </summary>
/// <param name="Overlap">
/// Son okumadan geriye yeniden bakılan süre. Siparişi oluşturulma tarihine göre süzen kanalda durum değişikliği (iptal,
/// kargoya verme) ancak bu pencerede yakalanır.
/// </param>
/// <param name="QueryClock">Tarih aralığı sorgusunun beklediği saat.</param>
/// <param name="OrderClock">Sipariş tarihinin saati.</param>
/// <param name="ShipByClock">Kargoya son verme tarihinin saati; kanal bildirmiyorsa null.</param>
/// <param name="Statuses">Kanala özel durumlar; ortak sözlükten (<see cref="SmartAlertOrderStatusMap"/>) önce bakılır.</param>
internal sealed record SmartAlertChannelTraits(
    string ProviderCode,
    TimeSpan Overlap,
    SmartAlertClock QueryClock,
    SmartAlertClock OrderClock,
    SmartAlertClock? ShipByClock = null,
    IReadOnlyDictionary<string, byte>? Statuses = null)
{
    /// <summary>Kanal yalnız kargolanmamış siparişleri listeler; listeden düşen sipariş kargoya verilmiş sayılır.</summary>
    public bool ListsOnlyWaitingOrders { get; init; }

    /// <summary>Geçmiş sipariş istenebilecek en uzun süre; null ise sınır yoktur.</summary>
    public TimeSpan? MaxHistory { get; init; }

    /// <summary>Okuyucu servis hatasında istisna yerine boş liste döner; boş sonuç ayrıca doğrulanır.</summary>
    public bool HidesReadErrors { get; init; }

    /// <summary>Site adresinin bulunduğu bağlantı ayarı; ürün adresleri göreli geliyorsa bununla tamamlanır.</summary>
    public string? SiteUrlSettingKey { get; init; }

    public bool HasShipDeadline => ShipByClock is not null;
}

/// <summary>İzlenebilen satış kanalları.</summary>
internal static class SmartAlertChannels
{
    private static readonly SmartAlertChannelTraits[] All =
    [
        // Trendyol sipariş paketlerini son hareketine göre süzer; kısa örtüşme yeter. Bölünen paketin yerine yenileri gelir.
        new("trendyol", TimeSpan.FromHours(2), SmartAlertClock.Utc, SmartAlertClock.TurkeyMarkedAsUtc, SmartAlertClock.Utc,
            new Dictionary<string, byte> { ["unpacked"] = SmartAlertCodes.OrderStatuses.Cancelled }),

        // Hepsiburada'da "Unpacked" paketi bozulmuş, yeniden paketlenmeyi bekleyen siparişi anlatır.
        new("hepsiburada", TimeSpan.FromDays(7), SmartAlertClock.Turkey, SmartAlertClock.Turkey, SmartAlertClock.Turkey,
            new Dictionary<string, byte> { ["unpacked"] = SmartAlertCodes.OrderStatuses.Waiting })
        {
            ListsOnlyWaitingOrders = true,
            MaxHistory = TimeSpan.FromDays(7)
        },

        new("boyner", TimeSpan.FromDays(7), SmartAlertClock.Turkey, SmartAlertClock.Utc, SmartAlertClock.Utc),
        new("beymen", TimeSpan.FromDays(2), SmartAlertClock.Turkey, SmartAlertClock.Turkey),

        // Ön sipariş (tamamlanmamış sepet), iptal, silinmiş, teslim öncesi iptal: durum metni boşsa kodu gelir.
        new("ticimax", TimeSpan.FromDays(2), SmartAlertClock.Turkey, SmartAlertClock.Turkey, null,
            new Dictionary<string, byte>
            {
                ["0"] = SmartAlertCodes.OrderStatuses.Cancelled,
                ["8"] = SmartAlertCodes.OrderStatuses.Cancelled,
                ["10"] = SmartAlertCodes.OrderStatuses.Cancelled,
                ["14"] = SmartAlertCodes.OrderStatuses.Cancelled
            })
        {
            HidesReadErrors = true,
            SiteUrlSettingKey = "siteurl"
        },

        new("ikas", TimeSpan.FromDays(2), SmartAlertClock.Utc, SmartAlertClock.Utc),
        new("shopify", TimeSpan.FromDays(1), SmartAlertClock.Utc, SmartAlertClock.Utc)
    ];

    private static readonly Dictionary<string, SmartAlertChannelTraits> ByCode = All.ToDictionary(t => t.ProviderCode);

    public static IReadOnlyCollection<string> Codes => ByCode.Keys;

    public static SmartAlertChannelTraits Get(string providerCode) => ByCode[providerCode];
}

/// <summary>Kanal saatinden UTC'ye ve UTC'den kanal saatine dönüşüm.</summary>
internal static class SmartAlertClockExtensions
{
    public static DateTime FromUtc(this SmartAlertClock clock, DateTime utc)
        => clock == SmartAlertClock.Utc
            ? DateTime.SpecifyKind(utc, DateTimeKind.Utc)
            : DateTime.SpecifyKind(SmartAlertTime.UtcToTurkey(utc), DateTimeKind.Unspecified);

    public static DateTime ToUtc(this SmartAlertClock clock, DateTime value) => clock switch
    {
        SmartAlertClock.TurkeyMarkedAsUtc => SmartAlertTime.TurkeyToUtc(value),
        // Saat dilimi açıkça yazılmışsa ona uyulur.
        SmartAlertClock.Turkey when value.Kind == DateTimeKind.Unspecified => SmartAlertTime.TurkeyToUtc(value),
        _ => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
