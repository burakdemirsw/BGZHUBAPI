using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// Sipariş takip sayfasının kullanım verileri: sayfayı kaç kişinin açtığı, siparişini gördüğü ve iade talebi açtığı.
    /// </summary>
    public interface IOrderTrackingUsageService
    {
        /// <summary>
        /// Müşterinin işlemini kaydeder. Tanınmayan işlem ya da şirketin kullanmadığı site sessizce yok sayılır;
        /// geçersiz bağlantı anahtarında <c>AppErrors.OrderTrackingLink*</c> fırlatır.
        /// </summary>
        Task RecordAsync(OrderTrackingUsageRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Şirketin son günlerdeki kullanımı. Kullanıcı şirkete erişemiyorsa <c>AppErrors.CompanyAccessDenied</c>.
        /// </summary>
        Task<OrderTrackingUsageStatsResponse> GetStatsAsync(
            Guid userId,
            OrderTrackingUsageStatsRequest request,
            CancellationToken cancellationToken = default);
    }
}
