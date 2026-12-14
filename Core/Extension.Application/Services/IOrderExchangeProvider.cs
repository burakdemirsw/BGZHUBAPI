using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Application.Services
{
    /// <summary>
    /// İade yerine değişim: siparişteki ürünün gönderilebilecek diğer bedenlerini / renklerini okur ve mağaza onaylayınca
    /// değişim siparişini sitede açar. Yeni site bu arayüzü uygular ve DI'a kaydedilir; uygulamayan sitede değişim sunulmaz.
    /// </summary>
    public interface IOrderExchangeProvider
    {
        /// <summary><c>ExtensionDefinitions.Code</c> (küçük harf), örn. <c>ticimax</c>.</summary>
        string ProviderCode { get; }

        /// <summary>
        /// Sitede sipariş açılabiliyor mu. False ise seçenekler okunur ama siparişi mağaza kendi panelinden açıp numarasını
        /// talebe yazar.
        /// </summary>
        bool CanCreateOrder { get; }

        /// <summary>
        /// Satırların yerine gönderilebilecek seçenekler: satışta, stokta ve fiyatı siparişteki seçenekle aynı olanlar (fiyat
        /// farkı alınmaz / ödenmez). Siparişte olmayan satır sonuçta yer almaz. Bağlantı / API hataları fırlatılır.
        /// </summary>
        Task<IReadOnlyList<OrderExchangeLineOptions>> GetOptionsAsync(
            Guid companyId,
            string orderNumber,
            IReadOnlyCollection<string> lineIds,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Değişim siparişini açar: müşteri, adres ve birim fiyat iade edilen siparişten alınır, müşteriden ödeme istenmez.
        /// Aynı <see cref="OrderExchangeOrderRequest.Reference"/> ile açılmış sipariş varsa yenisi açılmaz, o döner.
        /// </summary>
        Task<OrderExchangeOrderResult> CreateOrderAsync(
            Guid companyId,
            OrderExchangeOrderRequest request,
            CancellationToken cancellationToken = default);
    }
}
