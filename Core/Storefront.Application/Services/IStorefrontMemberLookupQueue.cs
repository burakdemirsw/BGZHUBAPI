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
}
