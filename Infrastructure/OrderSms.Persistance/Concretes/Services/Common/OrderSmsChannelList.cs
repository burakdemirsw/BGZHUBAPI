using System;
using System.Collections.Generic;
using System.Linq;
using OrderSms.Domain.Entities;

namespace OrderSms.Persistance.Concretes.Services.Common;

/// <summary>Bir sipariş kaynağının geçerli hali: bilinen kaynak tanımı + şirketin kararı.</summary>
/// <param name="IsKnown">dbo.OrderSmsProviderChannels'ta tanımlı mı.</param>
/// <param name="IsDecided">Şirket karar verdi mi; vermediyse <paramref name="IsSmsEnabled"/> varsayılandır.</param>
internal sealed record OrderSmsChannel(
    string Key,
    string Name,
    bool IsMarketplace,
    bool IsKnown,
    bool IsDecided,
    bool IsSmsEnabled,
    DateTime? LastSeenDate);

/// <summary>
/// "Bu kaynağın siparişine SMS gider mi" kuralının tek yeri; hem gönderim hem panel buradan okur. Şirketin kararı varsa
/// o, yoksa tanımdaki varsayılan geçerlidir. Tanımda olmayan kaynak kapalıdır: yeni bağlanan bir pazaryerinin
/// müşterilerine, şirket farkına varmadan SMS gitmesin.
/// </summary>
internal static class OrderSmsChannelList
{
    public static OrderSmsChannel Resolve(string key, string? name, OrderSmsProviderChannel? definition, OrderSmsChannelSetting? setting) => new(
        key,
        definition?.ChannelName ?? setting?.ChannelName ?? name ?? key,
        definition?.IsMarketplace ?? false,
        definition is not null,
        setting?.IsSmsEnabled is not null,
        setting?.IsSmsEnabled ?? definition?.IsSmsEnabledByDefault ?? false,
        setting?.LastSeenDate);

    /// <summary>Bilinen kaynaklar tanım sırasıyla, ardından siparişlerde görülen yeni kaynaklar (en son görülen önce).</summary>
    public static List<OrderSmsChannel> Build(
        IReadOnlyCollection<OrderSmsProviderChannel> definitions,
        IReadOnlyCollection<OrderSmsChannelSetting> settings)
    {
        var settingsByKey = settings.ToDictionary(s => s.ChannelKey, StringComparer.OrdinalIgnoreCase);
        var knownKeys = definitions.Select(d => d.ChannelKey).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var known = definitions
            .OrderBy(d => d.SortOrder)
            .Select(d => Resolve(d.ChannelKey, null, d, settingsByKey.GetValueOrDefault(d.ChannelKey)));
        var discovered = settings
            .Where(s => !knownKeys.Contains(s.ChannelKey))
            .OrderByDescending(s => s.LastSeenDate)
            .Select(s => Resolve(s.ChannelKey, null, null, s));

        return known.Concat(discovered).ToList();
    }
}
