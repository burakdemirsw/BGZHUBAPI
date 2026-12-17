using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;

namespace Extension.Application.Services.Cargo
{
    /// <summary>
    /// Gönderiyi sağlayıcı koduna göre ilgili kargo servisine devreder. Çağıran taraf (iade gönderisi,
    /// sipariş sevkiyatı ...) hangi firmanın servisinin çağrıldığını bilmez; firma <c>ExtensionDefinitions.Code</c>
    /// ile seçilir. Yeni bir firma eklemek: servisini yazıp buraya tek satır eşleme eklemek yeterlidir.
    /// </summary>
    public interface ICargoSenderService
    {
        /// <summary>Sağlayıcı kodu için kargo servisi tanımlı mı (dhlcargo, arascargo ...).</summary>
        bool IsSupported(string? providerCode);

        /// <summary>
        /// Gönderiyi ilgili firmada açar. Firma gönderiyi reddederse veya kod desteklenmiyorsa
        /// <c>AppErrors.Cargo*</c> fırlatılır; açılan gönderi <c>dbo.CargoShipments</c>'a yazılır.
        /// </summary>
        Task<CreateCargoResponse> CreateCargoAsync(
            Guid companyId,
            string providerCode,
            CreateCargoRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// İade gönderisini ilgili firmada açar. Firmanın iade ucu varsa o kullanılır (DHL
        /// createReturnOrder); yoksa normal gönderi açılır ve karşı taraf alıcı olarak yazılır.
        /// </summary>
        Task<CreateReturnCargoResponse> CreateReturnCargoAsync(
            Guid companyId,
            string providerCode,
            CreateReturnCargoRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Gönderiyi ilgili firmada iptal eder. Firma iptali reddederse veya kod desteklenmiyorsa
        /// <c>AppErrors.Cargo*</c> fırlatılır.
        /// </summary>
        Task<CancelCargoResponse> CancelCargoAsync(
            Guid companyId,
            string providerCode,
            CancelCargoRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>Firmanın gönderi hareketi sorgusu tanımlı mı (şu an yalnızca DHL).</summary>
        bool SupportsTracking(string? providerCode);

        /// <summary>
        /// Gönderinin hareketlerini firmaya giden referans numarasıyla okur (eskiden yeniye).
        /// Gönderi firmada henüz oluşmadıysa boş liste döner; firmanın hareket sorgusu yoksa
        /// <c>AppErrors.CargoProviderNotSupported</c> fırlatılır (önce <see cref="SupportsTracking"/>).
        /// </summary>
        Task<List<CargoShipmentMovement>> GetShipmentMovementsAsync(
            Guid companyId,
            string providerCode,
            string referenceId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Sitenin (Ticimax …) siparişe yazdığı takip numarasıyla gönderinin hareketleri (eskiden yeniye). Numara firmanın
        /// gönderi numarası ya da gönderi açılırken verilen referans olabilir; firma servisi ikisini de dener. Gönderi
        /// bulunamazsa boş liste; firmanın hareket sorgusu yoksa <c>AppErrors.CargoProviderNotSupported</c> (önce
        /// <see cref="SupportsTracking"/>).
        /// </summary>
        Task<List<CargoShipmentMovement>> FindShipmentMovementsAsync(
            Guid companyId,
            string providerCode,
            string trackingNumber,
            CancellationToken cancellationToken = default);
    }
}
