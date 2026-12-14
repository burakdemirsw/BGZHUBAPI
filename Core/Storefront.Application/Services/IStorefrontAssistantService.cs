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
    /// <summary>
    /// photo: ziyaretçinin bu mesajla gönderdiği fotoğraf (yoksa null). Mağazada fotoğrafa benzeyen ürünler aranır ve
    /// sonuç modele verilir; fotoğrafın adresi varsa model fotoğrafı da görür.
    /// </summary>
    Task<StorefrontAssistantReply> ReplyAsync(StorefrontWidget widget, StorefrontChatSession session, StorefrontVisitorPhoto? photo = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ziyaretçi siparişini karttaki formla (SMS kodu ya da sipariş numarası) bulduğunda, karttan önce sorduğu soruyu siparişe
    /// göre cevaplar. Sipariş kartı cevabın ilk kartıdır. Model cevap veremezse null; kart hazır metniyle gösterilir.
    /// </summary>
    Task<StorefrontAssistantReply?> ReplyToFoundOrderAsync(StorefrontWidget widget, StorefrontChatSession session, StorefrontOrderStatusCard card, CancellationToken cancellationToken = default);
}
