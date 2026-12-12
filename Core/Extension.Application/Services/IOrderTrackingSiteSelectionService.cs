using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// Şirketin Sipariş Takip &amp; İade'de hangi e-ticaret sitelerini kullandığı. Seçim WMS katmanındaki takip
    /// ekranı ayarındadır (<c>ecommerce_extension_codes</c>); Extension katmanı WMS'e referans veremediği için
    /// bu sözleşme üzerinden ulaşır, implementasyon Wms.Persistance'tadır.
    ///
    /// Kapatılan sitede müşteri paneli ve yeni sipariş bağlantısı çalışmaz. Personelin o siteden daha önce açılmış
    /// talepleri sonuçlandırması ve müşteriye gönderilmiş bağlantılar seçimden etkilenmez; bu yüzden denetim ortak
    /// sipariş okumasında (<see cref="IOrderTrackingOrderReader"/>) yapılmaz.
    /// </summary>
    public interface IOrderTrackingSiteSelectionService
    {
        /// <summary>Şirketin site seçimi; ayar hiç kaydedilmediyse <see cref="OrderTrackingSiteSelection.All"/>.</summary>
        Task<OrderTrackingSiteSelection> GetAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Site uygulamada kapatılmışsa <c>AppErrors.OrderTrackingSiteNotInUse</c>, seçim yapılmış şirkette
        /// extension yoksa <c>AppErrors.OrderTrackingExtensionNotFound</c> fırlatır.
        /// </summary>
        Task EnsureInUseAsync(Guid companyId, Guid extensionId, CancellationToken cancellationToken = default);
    }
}
