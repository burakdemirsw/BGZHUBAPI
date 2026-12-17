using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// "Ne Zaman Gelir?": ziyaretçinin seçtiği ile bugün sipariş verilirse ürünün en erken ve en geç teslim günü. Tarihi mağazanın
/// yazdığı sürelerden sunucu hesaplar (iş günü, bayramlar sayılmaz); site ve kargo firması sorulmaz.
/// </summary>
public interface IStorefrontDeliveryEstimateService
{
    /// <summary>Mağaza aracı açmış ve süreleri geçerli.</summary>
    bool IsEnabled(StorefrontWidget widget);

    /// <summary>
    /// estimate_delivery işlemi. Ürün sayfasındaki düğmeden gelen istekte (IsProductPage) ziyaretçinin isteğini ürünüyle sohbete yazar
    /// ve il formunu gösterir; adı ya da telefonu yoksa STOREFRONT_129. İl verilmezse form, verilirse tahmini teslim kartı döner
    /// (seçilen il ziyaretçinin mesajı olarak yazılır). Kapalıysa STOREFRONT_269, il listede yoksa STOREFRONT_270.
    /// </summary>
    Task<StorefrontActionResult> HandleAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontChatActionRequest request, CancellationToken cancellationToken = default);
}
