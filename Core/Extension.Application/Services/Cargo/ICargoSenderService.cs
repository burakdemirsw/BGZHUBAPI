using System;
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
    }
}
