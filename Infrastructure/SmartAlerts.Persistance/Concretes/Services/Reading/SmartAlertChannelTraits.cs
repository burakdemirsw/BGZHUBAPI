using System;
using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>
/// İzlenebilen sitenin farkları. Yalnız bildirim (webhook) gönderen siteler izlenir; yeni site = buraya kayıt + sitenin
/// bildirim alıcısı (IExtensionWebhookHandler) + sipariş okuyucusu (IWmsOrderSourceAdapter) + ürün okuyucuları
/// (IStorefrontCatalogProvider, IStorefrontProductLookupProvider).
/// </summary>
/// <param name="OrderDateIsLocal">Sipariş tarihi saat dilimi yazılmamış Türkiye saatidir.</param>
/// <param name="Statuses">Siteye özel sipariş durumları; ortak sözlükten (<see cref="SmartAlertOrderStatusMap"/>) önce bakılır.</param>
/// <param name="SiteUrlSettingKey">Site adresinin bulunduğu bağlantı ayarı; ürün adresleri göreli geliyorsa bununla tamamlanır.</param>
internal sealed record SmartAlertChannelTraits(
    string ProviderCode,
    bool OrderDateIsLocal,
    IReadOnlyDictionary<string, SmartAlertMappedStatus>? Statuses = null,
    string? SiteUrlSettingKey = null)
{
    /// <summary>Sitenin sipariş tarihinin UTC karşılığı.</summary>
    public DateTime OrderDateToUtc(DateTime value)
        => OrderDateIsLocal && value.Kind == DateTimeKind.Unspecified
            ? SmartAlertTime.TurkeyToUtc(value)
            : value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}

/// <summary>İzlenebilen siteler.</summary>
internal static class SmartAlertChannels
{
    private static readonly SmartAlertChannelTraits[] All =
    [
        // Ön sipariş (tamamlanmamış sepet), iptal, silinmiş, teslim öncesi iptal: durum metni boşsa kodu gelir.
        new("ticimax", OrderDateIsLocal: true,
            new Dictionary<string, SmartAlertMappedStatus>
            {
                ["0"] = SmartAlertMappedStatus.Dropped,
                ["8"] = SmartAlertMappedStatus.Cancelled,
                ["10"] = SmartAlertMappedStatus.Dropped,
                ["14"] = SmartAlertMappedStatus.Cancelled
            },
            SiteUrlSettingKey: "siteurl")
    ];

    private static readonly Dictionary<string, SmartAlertChannelTraits> ByCode = All.ToDictionary(t => t.ProviderCode);

    public static IReadOnlyCollection<string> Codes => ByCode.Keys;

    public static SmartAlertChannelTraits Get(string providerCode) => ByCode[providerCode];
}
