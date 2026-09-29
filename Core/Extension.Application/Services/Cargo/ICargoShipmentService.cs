using System;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;

namespace Extension.Application.Services.Cargo
{
    /// <summary>
    /// Kargo firmasında açılan gönderileri dbo.CargoShipments tablosuna yazar.
    /// Ham istek/cevap burada tutulmaz; o kayıt ExtensionRequestLogs'tadır.
    /// </summary>
    public interface ICargoShipmentService
    {
        /// <summary>
        /// Firmada açılmış gönderiyi kaydeder. Kayıt başarısız olursa çağıran akış bozulmaz.
        /// </summary>
        Task RecordAsync(CargoShipmentEntry entry);

        /// <summary>
        /// Referans numarasına ait açık gönderiyi iptal olarak işaretler.
        /// </summary>
        Task MarkCancelledAsync(Guid companyId, string providerCode, string referenceId);
    }
}
