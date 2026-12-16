using System;
using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Webhook;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>
/// İzlenebilen sitenin farkları. Yalnız bildirim (webhook) gönderen siteler izlenir; yeni site = buraya kayıt + sitenin
/// bildirim alıcısı (SmartAlertWebhookHandlerBase) + sipariş okuyucusu (IWmsOrderSourceAdapter) + ürün okuyucuları
/// (IStorefrontCatalogProvider, IStorefrontProductLookupProvider).
/// </summary>
/// <param name="OrderDateIsLocal">Sipariş tarihi saat dilimi yazılmamış Türkiye saatidir.</param>
/// <param name="Statuses">Siteye özel sipariş durumları; ortak sözlükten (<see cref="SmartAlertOrderStatusMap"/>) önce bakılır.</param>
/// <param name="SiteUrlSettingKey">Site adresinin bulunduğu bağlantı ayarı; ürün adresleri göreli geliyorsa bununla tamamlanır.</param>
/// <param name="SubscribedResources">
/// Bildirim adreslerini sitenin API'sinden bizim kaydettiğimiz sitede (ikas) kaydedilecek türler; site seçilince kaydedilir. Boşsa
/// adresleri firma sitenin panelinden girer (Ticimax).
/// </param>
internal sealed record SmartAlertChannelTraits(
    string ProviderCode,
    bool OrderDateIsLocal,
    IReadOnlyDictionary<string, SmartAlertMappedStatus>? Statuses = null,
    string? SiteUrlSettingKey = null,
    IReadOnlyCollection<string>? SubscribedResources = null)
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
            SiteUrlSettingKey: "siteurl"),
        // ikas: sipariş tarihi UTC'dir (unix ms). Durum, paketin karşılama durumu ya da siparişin durumudur; taslak satışa sayılmaz.
        new("ikas", OrderDateIsLocal: false,
            new Dictionary<string, SmartAlertMappedStatus>
            {
                ["draft"] = SmartAlertMappedStatus.Dropped,
                ["unfulfilled"] = SmartAlertMappedStatus.Waiting,
                ["partiallyfulfilled"] = SmartAlertMappedStatus.Waiting,
                ["partiallycancelled"] = SmartAlertMappedStatus.Waiting,
                ["readyforpickup"] = SmartAlertMappedStatus.Waiting,
                ["planned"] = SmartAlertMappedStatus.Waiting,
                ["cancelrequested"] = SmartAlertMappedStatus.Waiting,
                ["cancelrejected"] = SmartAlertMappedStatus.Waiting,
                ["waitingupsellaction"] = SmartAlertMappedStatus.Waiting,
                ["unabletodeliver"] = SmartAlertMappedStatus.Shipped,
                ["refundrequested"] = SmartAlertMappedStatus.Shipped,
                ["refundrequestaccepted"] = SmartAlertMappedStatus.Shipped,
                ["refundrejected"] = SmartAlertMappedStatus.Shipped,
                ["refunded"] = SmartAlertMappedStatus.Shipped,
                ["partiallyrefunded"] = SmartAlertMappedStatus.Shipped,
                ["returnparcelwaiting"] = SmartAlertMappedStatus.Shipped,
                ["returnintransit"] = SmartAlertMappedStatus.Shipped,
                ["returndelivered"] = SmartAlertMappedStatus.Shipped,
                ["returnrejected"] = SmartAlertMappedStatus.Shipped
            },
            SubscribedResources: IkasSmartAlertWebhookHandler.SubscribedResources)
    ];

    private static readonly Dictionary<string, SmartAlertChannelTraits> ByCode = All.ToDictionary(t => t.ProviderCode);

    public static IReadOnlyCollection<string> Codes => ByCode.Keys;

    public static SmartAlertChannelTraits Get(string providerCode) => ByCode[providerCode];
}
