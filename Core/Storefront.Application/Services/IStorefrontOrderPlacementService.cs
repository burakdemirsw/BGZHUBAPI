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
/// sipariş açmaz). Gönderimin sonucu belirsizse sipariş tekrar gönderilmez, "işleniyor" döner. Kartla ödemede onay siparişi
/// siteye yazmaz: sipariş "ödeme bekleniyor" olarak kaydedilir ve ödeme formu açılır; site siparişi ödeme alınınca görür.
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

    /// <summary>
    /// Kartla ödemesi alınmış ("gönderiliyor" yapılmış) siparişi siteye yazar; hata fırlatmaz. Sipariş yazılamazsa müşteriye
    /// yeniden ödememesi söylenir, mağazaya telefon bildirimi gider.
    /// </summary>
    Task<StorefrontActionResult> SendPaidAsync(StorefrontChatSession session, StorefrontOrder order, StorefrontPayment payment);

    /// <summary>
    /// Ödemesi alındı ama siparişe işlenemedi: nedenini kaydeder, mağazaya bildirir, müşteriye yeniden ödememesini söyleyen
    /// sonucu döner.
    /// </summary>
    Task<StorefrontActionResult> HoldPaidAsync(StorefrontOrder order, StorefrontPayment payment, StorefrontPaidHoldReason reason);
}

/// <summary>Alınan ödemenin siparişe işlenememe nedeni.</summary>
public enum StorefrontPaidHoldReason
{
    /// <summary>Müşteri ödeme formu açıkken siparişi değiştirdi ya da eksik tutar geldi.</summary>
    OrderChanged,
    /// <summary>Sipariş daha önce verilmişti; bu fazladan bir ödeme.</summary>
    AlreadyPlaced,
    /// <summary>Siparişin siteye gönderimi yarıda kaldı; sitede açılmış olabilir.</summary>
    SendInterrupted,
}
