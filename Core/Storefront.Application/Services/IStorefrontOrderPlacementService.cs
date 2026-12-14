using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sipariş onayı. Stok ve fiyat özet gösterilirken ve onay anında siteden okunur; okunamazsa sipariş verilmez
/// (StockCheckFailed). Özet değiştiyse (ya da istekteki anahtar güncel özetle eşleşmiyorsa) sipariş verilmez, güncel özet
/// döner; ürünlerin hepsi tükendiyse nedeniyle birlikte boş sepet döner. Sepet başına tek sipariş kaydı vardır (çift tıklama ikinci
/// sipariş açmaz). Gönderimin sonucu belirsizse sipariş tekrar gönderilmez, "işleniyor" döner. Kartla ödemede sipariş sitenin
/// ödeme sayfasında verilir, buraya gelmez.
/// </summary>
public interface IStorefrontOrderPlacementService
{
    /// <summary>
    /// Sepetteki ürünlerin stok ve fiyatını siteden okur, değişeni sepete işleyip kaydeder (tükenen satır çıkar, stoğu aşan
    /// adet düşer, fiyat güncellenir). Site okunamazsa hata verir (StockCheckFailed), sepete dokunmaz.
    /// </summary>
    Task<StorefrontStockCheck> CheckStockAsync(StorefrontWidget widget, StorefrontCart cart, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stok kontrolünden sonra sepetin güncel özet kartı (onay anahtarıyla); ürün kalmadıysa boş sepet kartı. Aynı istekte
    /// yapılmış kontrol <paramref name="stock"/> ile verilirse site yeniden okunmaz. Siteden gelen kişisel bilgiler telefon
    /// doğrulanmadıysa maskelidir.
    /// </summary>
    Task<StorefrontActionResult> BuildSummaryAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontCart cart, StorefrontCustomer customer, StorefrontStockCheck? stock = null, CancellationToken cancellationToken = default);

    Task<StorefrontActionResult> ConfirmAsync(
        StorefrontWidget widget,
        StorefrontChatSession session,
        string? confirmationKey,
        string? note,
        string? clientIp,
        CancellationToken cancellationToken = default);
}
