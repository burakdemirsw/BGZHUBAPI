#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;

namespace Extension.Persistance.Concretes.Services.OrderTracking
{
    /// <summary>
    /// <see cref="IOrderShipmentSourceService"/> implementasyonu. Sipariş extension'ın sağlayıcısından
    /// (<see cref="IOrderTrackingOrderReader"/> → Ticimax, ikas ...) okunur; sağlayıcı / extension doğrulaması,
    /// kapıda ödeme kuralı ve alıcı bilgisi (<see cref="OrderTrackingContactMapper"/>) sipariş takip akışıyla ortaktır.
    /// </summary>
    public sealed class OrderShipmentSourceService : IOrderShipmentSourceService
    {
        private readonly IOrderTrackingOrderReader _orderReader;

        public OrderShipmentSourceService(IOrderTrackingOrderReader orderReader)
        {
            _orderReader = orderReader;
        }

        /// <inheritdoc />
        public async Task<OrderShipmentSourceResponse> GetAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            // Sağlayıcı / extension / sipariş doğrulaması burada yapılır; sipariş yoksa hata fırlatır.
            var order = await _orderReader.ReadAsync(companyId, extensionId, orderNumber, cancellationToken);
            var cashOnDelivery = order.CashOnDelivery;

            return new OrderShipmentSourceResponse(
                order.OrderNumber,
                order.StatusName,
                order.State == OrderTrackingOrderState.Cancelled,
                cashOnDelivery is not null,
                cashOnDelivery?.IsCash,
                cashOnDelivery?.Amount ?? 0m,
                OrderTrackingContactMapper.ToContact(order));
        }
    }
}
