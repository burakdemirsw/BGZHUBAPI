using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbetten talep toplama: teklif, demo ya da görüşme isteyen ziyaretçi formu doldurur, talep Talepler ekranına düşer ve mağazaya
/// telefon bildirimi gider. Asistan formu yalnız gösterir; talebi ziyaretçi gönderir.
/// </summary>
public interface IStorefrontLeadService
{
    /// <summary>Ayarlar → Genel'deki anahtar.</summary>
    bool IsEnabled(StorefrontWidget widget);

    /// <summary>Talep formunun kartı; oturumda bilinen ad ve telefon (maskeli) yeniden sorulmaz.</summary>
    StorefrontLeadFormCard CreateForm(StorefrontChatSession session, string? topic);

    /// <summary>Formun "Gönder" düğmesi: talebi kaydeder ve mağazaya bildirir.</summary>
    Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, StorefrontClientContext client,
        CancellationToken cancellationToken = default);
}
