using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Ziyaretçiye ürün için beden önerir. Hesap sunucudadır (aynı bilgiye hep aynı cevap): ziyaretçinin ölçüleri, ürün
/// açıklamasındaki ölçüler, kalıp, esneklik ve manken bilgisi kullanılır. Forma yazılan ölçüler sohbete ziyaretçinin mesajı olarak
/// yazılır (asistan sonraki soruda bilir, temsilci görür); başka yerde saklanmaz.
/// </summary>
public interface IStorefrontSizeAdviceService
{
    /// <summary>Mağaza "Bedenimi Bul"u açmış; asistan sohbette beden önerir.</summary>
    bool IsEnabled(StorefrontWidget widget);

    /// <summary>"Bedenimi Bul" açık ve ürün sayfasındaki düğmesi de istenmiş; kapalıyken beden yalnız sohbette önerilir.</summary>
    bool ShowsPageButton(StorefrontWidget widget);

    /// <summary>Canlı okunmuş ürün için öneri; boy / kilo ya da ölçü yoksa form kartı döner.</summary>
    Task<StorefrontSizeAdvice> AdviseAsync(StorefrontWidget widget, StorefrontCatalogProductModel product, StorefrontSizeInput input, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürüne boy ve kilodan beden önerilebilir mi (aksesuar, ayakkabı ve tek beden üründe hayır). Dizindeki bilgiden anlaşılır;
    /// searchText: dizindeki arama metni, varyant değerlerini de taşır.
    /// </summary>
    bool CanAdvise(string name, string? category, string searchText);

    /// <summary>
    /// Sitenin ürün sayfası için form; ürün dizinde yoksa ya da boy ve kilodan beden önerilemiyorsa (aksesuar, tek beden) null.
    /// Her sayfa açılışında çağrıldığı için yalnız ürün dizinine bakılır, site okunmaz.
    /// </summary>
    Task<StorefrontSizeFormCard?> FindPageFormAsync(StorefrontWidget widget, string? productId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün sayfasındaki pencerenin sonucu (AI çağrılmaz, sohbete yazılmaz). Ziyaretçi zaten ürünün sayfasında olduğundan "Sepete ekle"
    /// seçenekleri dönmez. Mağaza ad ve telefon istiyorsa (IsSizeFinderContactRequired) biri yoksa STOREFRONT_129; ölçü ve ürün hataları
    /// recommend_size ile aynıdır.
    /// </summary>
    Task<StorefrontSizeResultCard> AdvisePageAsync(
        StorefrontWidget widget, StorefrontChatSession session, string? productId, StorefrontSizeInput input, CancellationToken cancellationToken = default);

    /// <summary>
    /// recommend_size işlemi (AI çağrılmaz): ürün sayfasındaki "Bedenimi Bul"dan gelen istekte formu gösterir, gönderilen formda bedeni
    /// hesaplar. Sayfadan gelen istekte mağaza ad ve telefon istiyorsa (IsSizeFinderContactRequired) biri yoksa STOREFRONT_129, geçersiz
    /// ölçüde STOREFRONT_157, ürüne beden önerilemiyorsa ya da "Bedenimi Bul" kapalıysa (sayfadan gelen istekte düğmesi kapalıysa)
    /// STOREFRONT_158 fırlatır.
    /// </summary>
    Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürünü erkek mi giyer: adından / kategorisinden, yazmıyorsa mağazanın ne sattığından anlaşılır. İkisini de satan mağazada
    /// null (ziyaretçiye sorulur).
    /// </summary>
    Task<bool?> FindIsMaleAsync(StorefrontWidget widget, string? productName, string? category, CancellationToken cancellationToken = default);
}
