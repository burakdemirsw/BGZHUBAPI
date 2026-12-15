using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>
    /// Müşteriye açık iade akışı: siparişe iade talebi açar, açılmış talepleri listeler ve
    /// iade paketinin gönderilebileceği kargo şirketlerini döner.
    /// </summary>
    public interface IWmsReturnClaimService
    {
        /// <summary>
        /// Siparişe iade talebi açar. Sipariş sağlayıcıda doğrulanır. İade ürün satırı ve adet bazındadır:
        /// siparişe birden çok talep açılabilir, ancak bir adet yalnızca bir kez talep edilir — iptal edilmemiş
        /// (açık, kabul ya da red) talepler adedi tüketir. Satır siparişte yoksa <c>WmsErrors.ReturnClaimLineNotInOrder</c>,
        /// kalan adet aşılırsa <c>WmsErrors.ReturnClaimQuantityExceeded</c>, hiç kalan yoksa
        /// <c>WmsErrors.ReturnClaimAllItemsClaimed</c>.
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
        /// Müşteriye açık uçlar kullandığı için IBAN ve hesap sahibi boş gelir.
        /// </summary>
        Task<List<WmsReturnClaimDetailResponse>> GetDetailByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// İade talebini onaylar (durum 4 Kabul) ve müşteriye bilgilendirme SMS'i gönderir.
        /// Belge numarası şirket içinde benzersiz olduğu için sağlayıcı ve sipariş numarası
        /// istenmez; ikisi de belgeden okunur. Talep iptal edilmiş veya daha önce sonuçlandırılmışsa
        /// <c>WmsErrors.ReturnClaim*</c> fırlatılır.
        /// </summary>
        Task<WmsReturnClaimDecisionResponse> ApproveAsync(
            Guid companyId,
            string claimNumber,
            WmsReturnClaimDecisionRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// İade talebini reddeder (durum 5 Red) ve müşteriye bilgilendirme SMS'i gönderir.
        /// </summary>
        Task<WmsReturnClaimDecisionResponse> RejectAsync(
            Guid companyId,
            string claimNumber,
            WmsReturnClaimDecisionRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// İade talebini personel kararıyla iptal eder (durum 9 İptal). İptal edilen talep, aynı siparişe
        /// yeni talep açılmasını engellemez. Talebin açık kargo gönderisi firmada da iptal edilir; firma
        /// iptali başaramazsa talep yine iptal edilir ve sebep yanıtta döner. Zaten iptal edilmiş talepte
        /// yalnızca açık kalan gönderinin iptali yeniden denenir; gönderi de yoksa
        /// <c>WmsErrors.ReturnClaimAlreadyCancelled</c> fırlatılır.
        /// </summary>
        Task<WmsReturnClaimCancelResponse> CancelAsync(
            Guid companyId,
            string claimNumber,
            WmsReturnClaimCancelRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// İade talebini satırları ve kargo gönderisi kayıtlarıyla birlikte kalıcı olarak siler.
        /// Açık kargo gönderisi olan talep silinmez (<c>WmsErrors.ReturnClaimHasOpenCargo</c>):
        /// firmadaki gönderi sahipsiz kalmasın diye önce talep iptal edilmelidir.
        /// </summary>
        Task DeleteAsync(
            Guid companyId,
            string claimNumber,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Şirketin iade taleplerini tüm detayıyla döner: eski WMS'e aktarım (dış senkron) için kullanılır.
        /// <paramref name="claimNumber"/> verilirse yalnızca o belge döner ve tarih aranmaz; verilmezse
        /// <paramref name="startDate"/> - <paramref name="endDate"/> aralığı zorunludur
        /// (<c>WmsErrors.ReturnClaimDateRangeRequired</c>) — aralık talep tarihine (<c>ClaimDate</c>) uygulanır.
        /// Liste en yeniden eskiye gelir.
        /// </summary>
        Task<List<WmsReturnClaimDetailResponse>> GetDetailByCompanyAsync(
            Guid companyId,
            DateTime? startDate,
            DateTime? endDate,
            string? claimNumber,
            CancellationToken cancellationToken = default);

        /// <summary>İade paketinin gönderilebileceği kargo şirketleri (aktif olanlar, sıralı).</summary>
        Task<List<WmsCargoCompanyResponse>> GetCargoCompaniesAsync(
            Guid companyId,
            CancellationToken cancellationToken = default);
    }
}
