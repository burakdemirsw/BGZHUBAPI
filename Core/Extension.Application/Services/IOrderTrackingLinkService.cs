using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// Şirketin müşteriye gönderdiği sipariş bağlantıları: bağlantıyı açan müşteri SMS doğrulaması
    /// yapmadan sipariş detayına ulaşır ve iade talebi açabilir. Personel bağlantıyı açar, listeler,
    /// kapatır ve SMS ile gönderir; müşteri uçları siparişi yalnızca bağlantının anahtarından çözer.
    /// </summary>
    public interface IOrderTrackingLinkService
    {
        /// <summary>
        /// Siparişe bağlantı açar. Site uygulamada kapatılmışsa <c>AppErrors.OrderTrackingSiteNotInUse</c>;
        /// sipariş sağlayıcıda doğrulanır (yoksa <c>AppErrors.OrderTracking*</c>);
        /// süre şirket ayarından (<c>order_tracking_link_lifetime_days</c>) okunur.
        /// <c>IsSendSms</c> true ise bağlantı siparişin telefonuna gönderilir; SMS hatası bağlantıyı geri almaz.
        /// </summary>
        /// <param name="request">Şirket, sağlayıcı, sipariş numarası ve SMS ile gönderilsin mi.</param>
        /// <param name="createdUserId">Bağlantıyı açan personel.</param>
        /// <param name="brandName">SMS metnindeki marka adı (takip ekranı ayarından).</param>
        /// <param name="smsProviderCode">SMS sağlayıcısı (takip ekranı ayarından); boşsa şirketin aktif SMS extension'ı.</param>
        /// <param name="cancellationToken">İptal belirteci.</param>
        Task<OrderTrackingLinkResultResponse> CreateAsync(
            CreateOrderTrackingLinkRequest request,
            Guid? createdUserId,
            string? brandName,
            string? smsProviderCode,
            CancellationToken cancellationToken = default);

        /// <summary>Şirketin bağlantıları, en yeniden eskiye. Arama sipariş numarasında yapılır.</summary>
        Task<PagedResult<OrderTrackingLinkResponse>> GetPagedAsync(
            PaginationRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>Bağlantıyı kapatır ya da yeniden açar. Bağlantı şirkete ait değilse <c>AppErrors.OrderTrackingLinkNotFound</c>.</summary>
        Task<OrderTrackingLinkResponse> SetActiveAsync(
            OrderTrackingLinkStatusRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Bağlantıyı siparişin telefonuna SMS ile gönderir. Kapalı veya süresi dolmuş bağlantı gönderilmez.
        /// </summary>
        Task<OrderTrackingLinkResultResponse> SendSmsAsync(
            OrderTrackingLinkSmsRequest request,
            string? brandName,
            string? smsProviderCode,
            CancellationToken cancellationToken = default);

        /// <summary>Şirkette etkin, sipariş okuması desteklenen ve uygulamada kullanılan sağlayıcılar.</summary>
        Task<List<OrderTrackingLinkProviderResponse>> GetProvidersAsync(
            Guid companyId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Müşteri bağlantısını siparişe çözer. Bağlantı yoksa / kapatılmışsa
        /// <c>AppErrors.OrderTrackingLinkNotFound</c>, süresi dolmuşsa <c>AppErrors.OrderTrackingLinkExpired</c>.
        /// </summary>
        Task<OrderTrackingLinkContextResponse> ResolveAsync(
            string token,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Müşteri bağlantıyı açtığında: bağlantıyı çözer, açılışı kaydeder ve siparişin detayını döner.
        /// </summary>
        Task<OrderTrackingLinkOrderResponse> GetOrderAsync(
            string token,
            CancellationToken cancellationToken = default);
    }
}
