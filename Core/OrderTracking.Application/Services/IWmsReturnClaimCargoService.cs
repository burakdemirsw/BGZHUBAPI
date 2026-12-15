using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// İade talebinin kargo gönderisi: talebe istinaden kargo firmasında gönderi açar, sonucu
    /// dbo.WmsReturnClaimCargos çapraz tablosuna yazar ve gerektiğinde iptal eder.
    /// Gönderi firmaya <c>ICargoSenderService</c> (Extension) üzerinden gider; paketi veren taraf
    /// siparişin müşterisidir ve adresi sağlayıcıdan (<c>IOrderTrackingService</c>) okunur.
    /// </summary>
    public interface IWmsReturnClaimCargoService
    {
        /// <summary>
        /// Talep için kargo gönderisi açar ve kaydeder. Talebin açık (iptal edilmemiş) bir gönderisi
        /// varsa yenisi açılmaz (<c>WmsErrors.ReturnClaimCargoAlreadyExists</c>).
        /// Talep açıldıktan hemen sonra <see cref="IWmsReturnClaimService"/> tarafından çağrılır;
        /// o akışta hata talebi kesmez. Gönderi açılamadıysa veya iptal edildiyse yeniden denemek
        /// için doğrudan da çağrılabilir.
        /// </summary>
        Task<WmsReturnClaimCargoResultResponse> CreateAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string claimNumber,
            CreateWmsReturnClaimCargoRequest request,
            string? createdIp = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Talebin açık kargo gönderisini firmada iptal eder ve kaydı iptal durumuna çeker.
        /// İptal sonrası aynı talebe yeni gönderi açılabilir.
        /// </summary>
        Task<WmsReturnClaimCargoResponse> CancelAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string claimNumber,
            CancellationToken cancellationToken = default);

        /// <summary>Siparişin iade taleplerine açılmış kargo gönderilerini (en yeniden eskiye) listeler.</summary>
        Task<List<WmsReturnClaimCargoResponse>> GetByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Siparişin iade taleplerine açılmış, iptal edilmemiş kargo gönderilerinin firma ve referans
        /// numarası (en yeni gönderi önce). Gönderi hareketleri bu referansla firmadan sorgulanır.
        /// </summary>
        Task<List<WmsReturnClaimCargoReferenceResponse>> GetOpenCargoReferencesByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Personel ekranı: talebin açık (iptal edilmemiş) iade gönderilerinin firma ve referans numarası.
        /// Talep şirket + talep numarasıyla bulunur; yoksa <c>WmsErrors.ReturnClaimNotFound</c> fırlatılır.
        /// </summary>
        Task<List<WmsReturnClaimCargoReferenceResponse>> GetOpenCargoReferencesByClaimAsync(
            Guid companyId,
            string claimNumber,
            CancellationToken cancellationToken = default);
    }
}
