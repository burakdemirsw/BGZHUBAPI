using System;
using System.Collections.Generic;
using Extension.Application.Services;
using SmartAlerts.Domain.Constants;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>Kanalların sipariş durumlarını ortak duruma çevirir. Karşılaştırma yalnız harf ve rakamla, küçük harfle yapılır.</summary>
internal static class SmartAlertOrderStatusMap
{
    private const string CancelledByPrefix = "cancelledby";

    private static readonly Dictionary<string, byte> Common = Build();

    /// <summary>Tanınmayan durum "bilinmiyor" döner: satışa sayılır, kargo süresi uyarısı vermez.</summary>
    public static byte Map(SmartAlertChannelTraits traits, string? sourceStatus)
    {
        var key = ExtensionCodeNormalizer.Normalize(sourceStatus);
        if (traits.Statuses?.TryGetValue(key, out var own) == true || Common.TryGetValue(key, out own))
            return own;

        return key.StartsWith(CancelledByPrefix, StringComparison.Ordinal)
            ? SmartAlertCodes.OrderStatuses.Cancelled
            : SmartAlertCodes.OrderStatuses.Unknown;
    }

    private static Dictionary<string, byte> Build()
    {
        var map = new Dictionary<string, byte>();
        Add(SmartAlertCodes.OrderStatuses.Waiting, "awaiting", "created", "open", "picking", "invoiced", "packaged", "readyforshipment");
        Add(SmartAlertCodes.OrderStatuses.Shipped,
            "shipped", "intransit", "atcollectionpoint", "delivered", "undelivered", "returned", "fulfilled",
            "kargoyaverildi", "teslimedildi", "iadeedildi", "teslimedilemedi");
        Add(SmartAlertCodes.OrderStatuses.Cancelled,
            "cancelled", "canceled", "unsupplied", "iptaledildi", "teslimoncesiiptal", "silinmis", "onsiparis");
        return map;

        void Add(byte status, params string[] keys)
        {
            foreach (var key in keys)
                map[key] = status;
        }
    }
}
