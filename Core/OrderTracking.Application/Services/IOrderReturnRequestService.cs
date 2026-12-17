using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Sipariş Takip &amp; İade'nin talep açma akışını başka uygulamalara (Web Sitesi AI Asistanı) açar. Akış talep
    /// tablolarını, kuralları, kargoyu, SMS'i ve bildirimi kullanır; implementasyon <c>WmsOrderReturnRequestService</c>'tir.
    ///
    /// Siparişin müşteriye ait olduğunu <b>çağıran</b> denetler (telefon doğrulaması). Site Sipariş Takip &amp; İade'de
    /// kapalıysa bütün metotlar <c>AppErrors.OrderTrackingSiteNotInUse</c> fırlatır.
    /// </summary>
    public interface IOrderReturnRequestService
    {
        /// <summary>Siparişe talep açılabiliyorsa formda sorulacaklar, açılamıyorsa nedenleri.</summary>
        Task<OrderReturnFormResult> GetFormAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>Değişimde satırların yerine istenebilecek beden / renkler; siteden anlık okunur.</summary>
        Task<IReadOnlyList<OrderReturnVariantOptions>> GetVariantsAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            IReadOnlyCollection<string> lineIds,
            CancellationToken cancellationToken = default);

        /// <summary>Talebi açar; kurala takılırsa müşteriye gösterilecek nedeni <c>AppErrors.OrderReturnRejected</c> ile fırlatır.</summary>
        Task<OrderReturnResult> CreateAsync(
            Guid companyId,
            Guid extensionId,
            OrderReturnRequest request,
            CancellationToken cancellationToken = default);
    }
}
