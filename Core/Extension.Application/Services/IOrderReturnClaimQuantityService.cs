using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// Sipariş satırlarının iade talebine girmiş adedi. İade belgeleri WMS katmanındadır; sipariş takip
    /// servisi (Extension) WMS'e referans veremediği için talep edilmiş adede bu sözleşme üzerinden ulaşır,
    /// implementasyon Wms.Persistance'tadır.
    ///
    /// Kural: bir satırın adedi, iptal edilmemiş her talepte tükenmiş sayılır — talebin açık, kabul ya da
    /// red olması fark etmez; yalnızca iptal edilen (9) talep adedi serbest bırakır.
    /// </summary>
    public interface IOrderReturnClaimQuantityService
    {
        /// <summary>
        /// Siparişin her satırı için iptal edilmemiş taleplerdeki toplam adedi döner (anahtar
        /// <see cref="OrderReturnLineReference.LineId"/>; talebi olmayan satır 0). Talep satırı sipariş
        /// satırına <c>ExternalClaimLineId</c> ile, kimlik yoksa barkodla eşlenir.
        /// </summary>
        Task<Dictionary<string, int>> GetClaimedQuantitiesAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            IReadOnlyCollection<OrderReturnLineReference> lines,
            CancellationToken cancellationToken = default);
    }
}
