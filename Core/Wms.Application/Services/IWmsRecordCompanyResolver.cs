using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Wms.Application.Services
{
    /// <summary>
    /// WMS kaydının hangi şirkete ait olduğunu bulur; uçların şirket denetimi (<c>WmsRecordAccessRequired</c>) bunu kullanır.
    /// Kendi <c>CompanyId</c>'si olmayan belge alt satırlarında (sipariş / fatura adresi, satır döviz tutarı) üst belgenin
    /// şirketi döner.
    /// </summary>
    public interface IWmsRecordCompanyResolver
    {
        /// <summary>Kaydın şirketi; kayıt yoksa <c>null</c>.</summary>
        /// <param name="recordType">WMS entity tipi (örn. <c>typeof(WmsReturnClaim)</c>).</param>
        Task<Guid?> FindCompanyIdAsync(Type recordType, Guid id, CancellationToken cancellationToken = default);

        /// <summary>
        /// İstek gövdesindeki başka kayıtlara bağlantıların (alan adı → Id; örn. <c>ClaimHeaderId</c>) şirketleri. WMS kaydına
        /// bağlanmayan alanlar ve bulunamayan kayıtlar atlanır.
        /// </summary>
        Task<IReadOnlyCollection<Guid>> FindReferencedCompanyIdsAsync(
            IReadOnlyDictionary<string, Guid> references, CancellationToken cancellationToken = default);
    }
}
