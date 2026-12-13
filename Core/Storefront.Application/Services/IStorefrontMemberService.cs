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
    /// Oturumun müşterisi varsa aranmaz. Site cevap vermezse sohbet durmaz, false döner.
    /// </summary>
    Task<bool> RecognizeAsync(StorefrontWidget widget, StorefrontChatSession session, string? clientIp, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sıradaki aramayı yapar (isteğin dışında, kendi kapsamında çağrılır): oturumu okur, telefonu hâlâ aynıysa ve müşterisi
    /// yoksa <see cref="RecognizeAsync"/> ile tanır. Tanınırsa açık panel ekranlarına bildirir; ziyaretçi sonucu sohbetin
    /// yoklamasında öğrenir.
    /// </summary>
    Task RecognizeQueuedAsync(StorefrontMemberLookup lookup, CancellationToken cancellationToken = default);

    /// <summary>
    /// Müşterinin sitedeki kayıtlı adresleri (en fazla 5, en son eklenen önce). Üyenin telefonu müşterininkiyle aynı
    /// değilse ya da site cevap vermezse boş döner; ziyaretçi adresini formla girer.
    /// </summary>
    Task<IReadOnlyList<StorefrontGatewaySavedAddress>> GetSavedAddressesAsync(StorefrontWidget widget, StorefrontCustomer customer, CancellationToken cancellationToken = default);
}
