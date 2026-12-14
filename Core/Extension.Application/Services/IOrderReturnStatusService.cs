using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// İade talebinin e-ticaret sitesindeki sipariş durumuna yansıtılması: siteyi koduna göre seçer
    /// (<see cref="IOrderReturnStatusProvider"/>) ve şirketin o site için seçtiği kuralı uygular
    /// (<see cref="IOrderReturnStatusRuleReader"/>). Sitenin sağlayıcısı yoksa ya da şirket ayarı açmadıysa hiçbir şey
    /// yapılmaz.
    /// </summary>
    public interface IOrderReturnStatusService
    {
        /// <summary>Sitede seçilebilen sipariş durumları; sitede durum değiştirilemiyorsa boş liste.</summary>
        IReadOnlyList<OrderReturnStatusOption> GetStatuses(string extensionCode);

        /// <summary>Ayar ilk kez açılırken önerilen seçim; sitede durum değiştirilemiyorsa null.</summary>
        OrderReturnStatusRule? GetSuggestedRule(string extensionCode);

        /// <summary>Talep açıldı: sipariş, kuralda siparişin tamamı / bir kısmı için seçilen duruma alınır.</summary>
        /// <param name="extensionCode">Siparişin sitesi (<c>ExtensionDefinitions.Code</c>).</param>
        /// <param name="isFullReturn">Siparişin iade edilebilir bütün ürünleri talep edildiyse true.</param>
        Task MarkRequestedAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            bool isFullReturn,
            CancellationToken cancellationToken = default);

        /// <summary>Talep onaylandı / reddedildi: sipariş, kuralda bu sonuç için seçilen duruma alınır.</summary>
        /// <param name="extensionCode">Siparişin sitesi (<c>ExtensionDefinitions.Code</c>).</param>
        Task MarkDecidedAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            bool isApproved,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Siparişin açık talebi kalmadı: sipariş iade talebinden önceki durumuna döndürülür. Ayar sonradan kapatıldıysa da
        /// çalışır; yoksa açıkken değiştirilmiş sipariş iade durumunda kalırdı.
        /// </summary>
        /// <param name="extensionCode">Siparişin sitesi (<c>ExtensionDefinitions.Code</c>).</param>
        Task RestoreAsync(
            Guid companyId,
            string extensionCode,
            string orderNumber,
            CancellationToken cancellationToken = default);
    }
}
