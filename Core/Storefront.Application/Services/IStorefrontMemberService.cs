using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Order;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// E-ticaret sitesindeki üyeyi sohbette girilen telefonla tanır ve kayıtlı adreslerini okur. Telefon SMS ile
/// doğrulanmadıkça üyenin bilgileri ziyaretçiye açık gösterilmez (bkz. StorefrontChatSession.IsCustomerRecognized,
/// StorefrontCart.IsSavedAddress).
/// </summary>
public interface IStorefrontMemberService
{
    /// <summary>
    /// Oturumun telefonuyla (VisitorPhone) sitede üye arar; bulursa müşteri olarak kaydeder, oturuma bağlar ve true döner.
    /// Oturumun müşterisi varsa aranmaz; sıradaki araması sürüyorsa yenisi açılmaz, onun sonucu beklenir. Site cevap vermezse
    /// ya da numarayla üye bulamazsa aynı numaranın önceki sohbetlerdeki üye kaydı kullanılır; o da yoksa sohbet durmaz, false
    /// döner.
    /// </summary>
    Task<bool> RecognizeAsync(StorefrontWidget widget, StorefrontChatSession session, string? clientIp, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sıradaki aramayı yapar (isteğin dışında, kendi kapsamında çağrılır): oturumu okur, telefonu hâlâ aynıysa ve müşterisi
    /// yoksa sitede arar. Tanınırsa açık panel ekranlarına bildirir (ziyaretçi sonucu sohbetin yoklamasında öğrenir) ve adres
    /// adımında beklenmesin diye üyenin adreslerini önceden okur.
    /// </summary>
    Task RecognizeQueuedAsync(StorefrontMemberLookup lookup, CancellationToken cancellationToken = default);

    /// <summary>
    /// Müşterinin sitedeki kayıtlı adresleri (en fazla 5, en son eklenen önce). Üyenin telefonu müşterininkiyle aynı
    /// değilse, sitede adresi yoksa ya da site cevap vermezse sohbette daha önce kullandığı adresler; onlar da yoksa boş döner
    /// ve ziyaretçi adresini formla girer.
    /// </summary>
    Task<IReadOnlyList<StorefrontSavedAddress>> GetSavedAddressesAsync(StorefrontWidget widget, StorefrontCustomer customer, CancellationToken cancellationToken = default);

    /// <summary>
    /// <see cref="GetSavedAddressesAsync"/> ile önerilen adresi müşterinin teslimat adresi yapar; adres artık yoksa ya da
    /// okunamıyorsa null. Kaydetmez.
    /// </summary>
    Task<StorefrontCustomerAddress?> UseSavedAddressAsync(StorefrontWidget widget, StorefrontCustomer customer, string? savedAddressId, CancellationToken cancellationToken = default);
}
