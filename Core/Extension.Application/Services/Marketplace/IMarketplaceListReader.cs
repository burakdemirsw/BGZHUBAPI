using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Listeleme tool'unu bütün sayfalarıyla çalıştırır (sohbetteki listenin dışa aktarılması). Yalnız kendi kataloğundaki
/// okuma tool'larını çalıştırır; yazma tool'u buradan çağrılamaz.
/// </summary>
public interface IMarketplaceListReader
{
    /// <summary>Tool'un listesi bütün sayfalarıyla okunabiliyor mu.</summary>
    bool CanRead(string toolName);

    /// <summary>
    /// Tool'u verilen her argümanla, sayfa parametrelerini kendisi yöneterek çalıştırır ve kayıtları birleştirir.
    /// </summary>
    /// <param name="argumentsList">Aynı tool'un çağrı argümanları (ör. günlere bölünmüş aralıklar).</param>
    Task<MarketplaceListResult> ReadAllAsync(
        Guid companyId,
        string toolName,
        IReadOnlyList<string> argumentsList,
        CancellationToken cancellationToken = default);
}
