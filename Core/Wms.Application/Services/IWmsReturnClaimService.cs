using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Return;

namespace Wms.Application.Services
{
    /// <summary>
    /// Müşteriye açık iade akışı: siparişe iade talebi açar, açılmış talepleri listeler ve
    /// iade paketinin gönderilebileceği kargo şirketlerini döner.
    /// </summary>
    public interface IWmsReturnClaimService
    {
        /// <summary>
        /// Siparişe iade talebi açar. Sipariş sağlayıcıda doğrulanır; aynı sipariş için iptal edilmemiş
        /// bir talep varsa yenisi açılmaz (<c>WmsErrors.ReturnClaimAlreadyExists</c>).
        /// Talep yazıldıktan sonra paket kargo firmasına da bildirilir
        /// (<see cref="IWmsReturnClaimCargoService"/>). Bu adım talebi <b>kesmez</b>: gönderi
        /// açılamazsa talep açık kalır, sonuçta <c>IsCargoCreated=false</c> ve hata mesajı döner.
        /// </summary>
        Task<WmsReturnClaimResultResponse> CreateAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CreateWmsReturnClaimRequest request,
            string? createdIp = null,
            CancellationToken cancellationToken = default);

        /// <summary>Siparişe açılmış iade taleplerini (ürün satırlarıyla) en yeniden eskiye listeler.</summary>
        Task<List<WmsReturnClaimListResponse>> GetByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Sipariş numarasına göre iade talebini tüm detayıyla (kod açıklamaları, kargo bilgisi,
        /// ürün satırları) döner. Aynı siparişe birden çok talep açılmış olabilir; liste en yeniden eskiye gelir.
        /// </summary>
        Task<List<WmsReturnClaimDetailResponse>> GetDetailByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// İade talebini onaylar (durum 4 Kabul) ve müşteriye bilgilendirme SMS'i gönderir.
        /// Talep iptal edilmiş veya daha önce sonuçlandırılmışsa <c>WmsErrors.ReturnClaim*</c> fırlatılır.
        /// </summary>
        Task<WmsReturnClaimDecisionResponse> ApproveAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string claimNumber,
            WmsReturnClaimDecisionRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// İade talebini reddeder (durum 5 Red) ve müşteriye bilgilendirme SMS'i gönderir.
        /// </summary>
        Task<WmsReturnClaimDecisionResponse> RejectAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string claimNumber,
            WmsReturnClaimDecisionRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>İade paketinin gönderilebileceği kargo şirketleri (aktif olanlar, sıralı).</summary>
        Task<List<WmsCargoCompanyResponse>> GetCargoCompaniesAsync(
            Guid companyId,
            CancellationToken cancellationToken = default);
    }
}
