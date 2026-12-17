using System;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Şirketin Sipariş Takip &amp; İade'de hangi e-ticaret sitelerini kullandığı. Seçim takip ekranı
    /// ayarındadır (<c>WmsOrderTrackingSettings</c> → <c>ecommerce_extension_codes</c>); implementasyon
    /// <c>WmsOrderTrackingSiteSelectionService</c>'tir.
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
        /// Site uygulamada kapatılmışsa <c>AppErrors.OrderTrackingSiteNotInUse</c>, uygulama o sitede hiç çalışmıyorsa
        /// (Shopify) <c>AppErrors.OrderTrackingProviderNotSupported</c>, extension yoksa
        /// <c>AppErrors.OrderTrackingExtensionNotFound</c> fırlatır.
        /// </summary>
        Task EnsureInUseAsync(Guid companyId, Guid extensionId, CancellationToken cancellationToken = default);
    }
}
