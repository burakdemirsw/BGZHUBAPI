using System;
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Website.RateLimit;

/// <summary>
/// ikas istek sınırlarının sayacı; her mağazanın trafiği ayrı tutulur. Tek örnektir (singleton): panel, arka plan işleri ve
/// sohbet aynı mağazanın hakkını birlikte harcar.
/// </summary>
public sealed class IkasRequestLimiter(TimeProvider timeProvider, ILogger<IkasRequestLimiter> logger)
{
    private readonly ConcurrentDictionary<string, IkasStoreTraffic> _stores = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="storeName">Mağazanın <c>.myikas.com</c>'suz adı.</param>
    public IkasStoreTraffic For(string storeName)
        => _stores.GetOrAdd(storeName, name => new IkasStoreTraffic(name, timeProvider, logger));
}
