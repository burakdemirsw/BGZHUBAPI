#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using TicimaxOrderService;

namespace Extension.Persistance.Concretes.Services.OrderTracking
{
    /// <summary>
    /// <see cref="IOrderShipmentSourceService"/> implementasyonu (Ticimax).
    ///
    /// Alıcı bilgisi sipariş takip servisinin maskelenmemiş iletişim metodundan okunur
    /// (<see cref="IOrderTrackingService.GetOrderCustomerContactAsync"/>): sağlayıcı/extension doğrulaması
    /// ve adres birleştirme kuralı tek yerde kalır. Ödeme satırları ve durum için sipariş sağlayıcıdan
    /// ikinci kez okunur.
    /// </summary>
    public sealed class OrderShipmentSourceService : IOrderShipmentSourceService
    {
        /// <summary>Ticimax ödeme satırının onay durumu: 1 Onaylandı. Kapıda ödeme sipariş anında onaylı gelir.</summary>
        private const int ApprovedPaymentStatus = 1;

        /// <summary>Ticimax ödeme tipi: 2 Kapıda Ödeme (Nakit), 3 Kapıda Ödeme (Kredi Kartı).</summary>
        private const int CashOnDeliveryCashType = 2;
        private const int CashOnDeliveryCardType = 3;

        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        private readonly IOrderTrackingService _orderTrackingService;
        private readonly ITicimaxService _ticimaxService;

        public OrderShipmentSourceService(IOrderTrackingService orderTrackingService, ITicimaxService ticimaxService)
        {
            _orderTrackingService = orderTrackingService;
            _ticimaxService = ticimaxService;
        }

        /// <inheritdoc />
        public async Task<OrderShipmentSourceResponse> GetAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            // Sağlayıcı / extension / sipariş doğrulaması burada yapılır; sipariş yoksa hata fırlatır.
            var recipient = await _orderTrackingService.GetOrderCustomerContactAsync(
                companyId, extensionId, orderNumber, cancellationToken);

            var normalizedOrderNumber = orderNumber.Trim();
            var order = await _ticimaxService.GetOrderByOrderNumberAsync(companyId, normalizedOrderNumber, cancellationToken)
                ?? throw AppErrors.OrderTrackingOrderNotFound;

            var codPayments = (order.Odemeler ?? [])
                .Where(payment => payment.Onaylandi == ApprovedPaymentStatus
                               && payment.OdemeTipi is CashOnDeliveryCashType or CashOnDeliveryCardType)
                .ToList();

            var isCashOnDelivery = codPayments.Count > 0;
            var statusName = Trim(order.SiparisDurumu);

            return new OrderShipmentSourceResponse(
                Trim(order.SiparisNo) ?? normalizedOrderNumber,
                statusName,
                IsCancelledStatus(statusName),
                isCashOnDelivery,
                ResolveIsCashPayment(codPayments),
                isCashOnDelivery ? ResolveCodAmount(order, codPayments) : 0m,
                recipient);
        }

        /// <summary>
        /// Kapıda tahsil edilecek tutar: kapıda ödeme satırlarının tutarı (hediye çeki + kapıda ödeme gibi
        /// karma ödemede yalnızca kapıda ödenecek kısım). Satır tutarı gelmezse siparişin genel toplamı.
        /// </summary>
        private static decimal ResolveCodAmount(WebSiparis order, List<WebSiparisOdeme> codPayments)
        {
            var amount = codPayments.Sum(payment => payment.Tutar);
            if (amount <= 0)
                amount = order.SiparisToplamTutari;

            return Math.Round((decimal)amount, 2, MidpointRounding.AwayFromZero);
        }

        /// <summary>Tüm kapıda ödeme satırları nakitse true, kartlaysa false; karışıksa firmanın varsayılanı (null).</summary>
        private static bool? ResolveIsCashPayment(List<WebSiparisOdeme> codPayments)
        {
            if (codPayments.Count == 0)
                return null;
            if (codPayments.All(payment => payment.OdemeTipi == CashOnDeliveryCashType))
                return true;
            if (codPayments.All(payment => payment.OdemeTipi == CashOnDeliveryCardType))
                return false;
            return null;
        }

        /// <summary>Sağlayıcı iptali farklı metinlerle yazar ("İptal", "İptal Edildi", "Kısmi İptal" ...).</summary>
        private static bool IsCancelledStatus(string? statusName) =>
            statusName is not null && statusName.ToLower(Turkish).Contains("iptal", StringComparison.Ordinal);

        private static string? Trim(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
