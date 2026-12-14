using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;

namespace Storefront.Application.Services;

/// <summary>
/// Sitedeki üyeyi tanıma aramalarının bellekteki sırası. Telefonu kaydeden istek aramayı beklemez (sitenin servisi saniyeler
/// sürer); ziyaretçi sohbete hemen başlar. Sıra kalıcı değildir: API kapanınca kaybolan ya da sıra doluyken alınmayan arama
/// "Siparişi tamamla"da yeniden yapılır.
/// </summary>
public interface IStorefrontMemberLookupQueue
{
    void Enqueue(StorefrontMemberLookup lookup);

    /// <summary>
    /// Oturumun bu numarayla sırada bekleyen ya da süren araması bitene kadar en çok <paramref name="limit"/> kadar bekler.
    /// Arama bittiyse (ya da hiç yoksa) true, süre dolduysa false.
    /// </summary>
    Task<bool> WaitAsync(Guid sessionId, string phone, TimeSpan limit, CancellationToken cancellationToken = default);
}
