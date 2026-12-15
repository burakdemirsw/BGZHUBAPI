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

    /// <summary>
    /// Sitenin ürün sayfası için form; ürün dizinde yoksa ya da boy ve kilodan beden önerilemiyorsa (aksesuar, tek beden) null.
    /// Her sayfa açılışında çağrıldığı için yalnız ürün dizinine bakılır, site okunmaz.
    /// </summary>
    Task<StorefrontSizeFormCard?> FindPageFormAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken = default);

    /// <summary>Ürünü canlı okuyup beden önerir (Card her zaman doludur). Ürün bulunamazsa, önerilemiyorsa ya da ölçü geçersizse hata fırlatır.</summary>
    Task<StorefrontSizeAdvice> AdviseAsync(StorefrontWidget widget, string? productId, StorefrontSizeInput input, CancellationToken cancellationToken = default);

    /// <summary>Beden formunun gönderilmesi (AI çağrılmaz). Geçersiz ölçüde STOREFRONT_157 fırlatır.</summary>
    Task<StorefrontActionResult> HandleFormAsync(StorefrontWidget widget, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürünü erkek mi giyer: adından / kategorisinden, yazmıyorsa mağazanın ne sattığından anlaşılır. İkisini de satan mağazada
    /// null (ziyaretçiye sorulur).
    /// </summary>
    Task<bool?> FindIsMaleAsync(StorefrontWidget widget, string? productName, string? category, CancellationToken cancellationToken = default);
}
