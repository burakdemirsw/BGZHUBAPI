using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Ziyaretçiye ürün için beden önerir. Hesap sunucudadır (aynı bilgiye hep aynı cevap): ziyaretçinin ölçüleri, ürün
/// açıklamasındaki ölçüler, kalıp, esneklik ve manken bilgisi kullanılır. Ziyaretçinin ölçüleri ayrıca kaydedilmez.
/// </summary>
public interface IStorefrontSizeAdviceService
{
    /// <summary>Canlı okunmuş ürün için öneri; boy / kilo ya da ölçü yoksa form kartı döner.</summary>
    Task<StorefrontSizeAdvice> AdviseAsync(StorefrontWidget widget, StorefrontCatalogProductModel product, StorefrontSizeInput input, CancellationToken cancellationToken = default);

    /// <summary>Beden formunun gönderilmesi (AI çağrılmaz). Geçersiz ölçüde STOREFRONT_157 fırlatır.</summary>
    Task<StorefrontActionResult> HandleFormAsync(StorefrontWidget widget, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);
}
