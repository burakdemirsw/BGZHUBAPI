using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbetin AI cevabı. Ziyaretçi mesajı kaydedildikten sonra çağrılır; oturumun son mesajlarını, mağaza bilgilerini
/// ve ürün araçlarını kullanarak cevap ve kart üretir. Hata olursa istisna fırlatmaz, özür metni döner.
/// AI sepete ekleme ya da sipariş yapamaz; bu işler kart düğmeleriyle yapılır.
/// </summary>
public interface IStorefrontAssistantService
{
    Task<StorefrontAssistantReply> ReplyAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken = default);
}
