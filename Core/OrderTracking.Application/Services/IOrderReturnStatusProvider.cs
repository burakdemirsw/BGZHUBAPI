using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// İade talebini e-ticaret sitesindeki siparişin durumuna yazan sağlayıcı. Sipariş durumu değiştirilebilen her site
    /// (Ticimax: sipariş durumu; Shopify: sipariş etiketi) bu arayüzü uygular ve DI'a kaydedilir; uygulamayan sitede (ikas:
    /// API'si siparişin durumunu / etiketini değiştirmiyor) sipariş durumu değişmez.
    /// Hangi adımda hangi duruma geçileceğini şirketin kuralı söyler (<see cref="OrderReturnStatusRule"/>).
    /// </summary>
    public interface IOrderReturnStatusProvider
    {
        /// <summary><c>ExtensionDefinitions.Code</c> (küçük harf), örn. <c>ticimax</c>.</summary>
        string ProviderCode { get; }

        /// <summary>Ayar ekranında seçilebilen durumlar, gösterim sırasıyla.</summary>
        IReadOnlyList<OrderReturnStatusOption> Statuses { get; }

        /// <summary>Ayar ilk kez açılırken önerilen seçim; kendiliğinden uygulanmaz.</summary>
        OrderReturnStatusRule SuggestedRule { get; }

        /// <summary>
        /// Talep açıldı: siparişi kuraldaki duruma alır. Sipariş zaten bu durumdaysa ya da iade / iptal akışında daha ileri
        /// bir durumdaysa değiştirmez. Bağlantı / API hataları fırlatılır.
        /// </summary>
        /// <param name="isFullReturn">Siparişin iade edilebilir bütün ürünleri talep edildiyse true, bir kısmıysa false.</param>
        Task MarkRequestedAsync(
            Guid companyId,
            string orderNumber,
            OrderReturnStatusRule rule,
            bool isFullReturn,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Talep onaylandı / reddedildi: siparişi kuraldaki duruma alır. İptal edilmiş ya da iadesi tamamlanmış siparişe
        /// dokunmaz. Bağlantı / API hataları fırlatılır.
        /// </summary>
        Task MarkDecidedAsync(
            Guid companyId,
            string orderNumber,
            OrderReturnStatusRule rule,
            bool isApproved,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Siparişi iade talebinden önceki durumuna döndürür. Sipariş artık talebin koyduğu bir durumda değilse (mağaza
        /// sitede değiştirdiyse) dokunmaz. Önceki durum bulunamazsa ve bağlantı / API hatalarında istisna fırlatılır.
        /// </summary>
        Task RestoreAsync(
            Guid companyId,
            string orderNumber,
            OrderReturnStatusRule rule,
            CancellationToken cancellationToken = default);
    }
}
