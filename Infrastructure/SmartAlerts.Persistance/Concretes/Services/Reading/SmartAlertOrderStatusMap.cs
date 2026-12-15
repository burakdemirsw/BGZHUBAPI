using System;
using System.Collections.Generic;
using Extension.Application.Services;
using SmartAlerts.Domain.Constants;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>Kanalın sipariş durumunun ortak karşılığı.</summary>
/// <param name="Code">SmartAlertCodes.OrderStatuses.</param>
/// <param name="IsCancellation">
/// Sipariş iptal edildi; "Sipariş iptal edildi" uyarısına girer. Satışa sayılmayan ama iptal olmayan durumlar (<see cref="Dropped"/>)
/// girmez.
/// </param>
internal readonly record struct SmartAlertMappedStatus(byte Code, bool IsCancellation)
{
    public static readonly SmartAlertMappedStatus Unknown = new(SmartAlertCodes.OrderStatuses.Unknown, false);
    public static readonly SmartAlertMappedStatus Waiting = new(SmartAlertCodes.OrderStatuses.Waiting, false);
    public static readonly SmartAlertMappedStatus Shipped = new(SmartAlertCodes.OrderStatuses.Shipped, false);
    public static readonly SmartAlertMappedStatus Cancelled = new(SmartAlertCodes.OrderStatuses.Cancelled, true);

    /// <summary>
    /// Satışa sayılmaz ama iptal de değildir: bölündüğü için yerine yenileri açılan paket, tamamlanmamış sepet (ön sipariş), silinen
    /// sipariş.
    /// </summary>
    public static readonly SmartAlertMappedStatus Dropped = new(SmartAlertCodes.OrderStatuses.Cancelled, false);
}

/// <summary>Kanalların sipariş durumlarını ortak duruma çevirir. Karşılaştırma yalnız harf ve rakamla, küçük harfle yapılır.</summary>
internal static class SmartAlertOrderStatusMap
{
    private const string CancelledByPrefix = "cancelledby";

    private static readonly Dictionary<string, SmartAlertMappedStatus> Common = Build();

    /// <summary>Tanınmayan durum "bilinmiyor" döner: satışa sayılır, kargo süresi uyarısı vermez.</summary>
    public static SmartAlertMappedStatus Map(SmartAlertChannelTraits traits, string? sourceStatus)
    {
        var key = ExtensionCodeNormalizer.Normalize(sourceStatus);
        if (traits.Statuses?.TryGetValue(key, out var own) == true || Common.TryGetValue(key, out own))
            return own;

        return key.StartsWith(CancelledByPrefix, StringComparison.Ordinal)
            ? SmartAlertMappedStatus.Cancelled
            : SmartAlertMappedStatus.Unknown;
    }

    private static Dictionary<string, SmartAlertMappedStatus> Build()
    {
        var map = new Dictionary<string, SmartAlertMappedStatus>();
        Add(SmartAlertMappedStatus.Waiting, "awaiting", "created", "open", "picking", "invoiced", "packaged", "readyforshipment");
        Add(SmartAlertMappedStatus.Shipped,
            "shipped", "intransit", "atcollectionpoint", "delivered", "undelivered", "returned", "fulfilled",
            "kargoyaverildi", "teslimedildi", "iadeedildi", "teslimedilemedi");
        Add(SmartAlertMappedStatus.Cancelled, "cancelled", "canceled", "unsupplied", "iptaledildi", "teslimoncesiiptal");
        Add(SmartAlertMappedStatus.Dropped, "silinmis", "onsiparis");
        return map;

        void Add(SmartAlertMappedStatus status, params string[] keys)
        {
            foreach (var key in keys)
                map[key] = status;
        }
    }
}
