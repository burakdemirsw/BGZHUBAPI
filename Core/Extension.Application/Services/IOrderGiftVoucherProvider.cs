using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// Para iadesi yerine sitede hediye çeki açan sağlayıcı. Hediye çeki açılabilen site bu arayüzü uygular ve DI'a
    /// kaydedilir; uygulamayan sitede çeki mağaza kendi panelinden açıp kodunu talebe yazar.
    /// </summary>
    public interface IOrderGiftVoucherProvider
    {
        /// <summary><c>ExtensionDefinitions.Code</c> (küçük harf), örn. <c>ticimax</c>.</summary>
        string ProviderCode { get; }

        /// <summary>
        /// Çeki siparişin üyesine açar ve siteden geri okur: tutar sitede istenenden farklı görünüyorsa hata fırlatılır, kod
        /// müşteriye verilmez. Siparişin üyesi yoksa ve bağlantı / API hatalarında da istisna fırlatılır.
        /// </summary>
        Task<OrderGiftVoucherResult> CreateAsync(
            Guid companyId,
            OrderGiftVoucherRequest request,
            CancellationToken cancellationToken = default);
    }
}
