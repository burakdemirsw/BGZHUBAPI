using System;
using System.Threading;
using System.Threading.Tasks;

namespace Wms.Application.Services
{
    /// <summary>
    /// Şirket bazlı kod sıra numarası üreteci (dbo.WmsCodeSequences). Müşteri kodu, sipariş numarası ve
    /// depo kodu gibi <c>1-{tür}-{sıra}</c> biçimindeki kodların sıra numarası buradan alınır.
    /// Satır <c>UPDLOCK, HOLDLOCK</c> ile kilitlendiği için eşzamanlı çağrılar aynı numarayı üretemez.
    /// </summary>
    public interface IWmsCodeSequenceService
    {
        /// <summary>
        /// Sıradaki numarayı döner ve satırı ilerletir. Çağıranın açık transaction'ı varsa numara
        /// o transaction'a dahildir; geri alınırsa numara da geri alınır.
        /// </summary>
        Task<long> NextNumberAsync(Guid companyId, string sequenceCode, Guid userId, CancellationToken cancellationToken = default);
    }
}
