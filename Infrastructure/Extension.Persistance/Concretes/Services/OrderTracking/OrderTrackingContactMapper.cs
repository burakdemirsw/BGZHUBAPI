#nullable enable
using Extension.Application.DTOs.OrderTracking;

namespace Extension.Persistance.Concretes.Services.OrderTracking
{
    /// <summary>
    /// Siparişin maskelenmemiş iletişim bilgisi; iade gönderisi ve sipariş gönderisi aynı kuralı kullanır.
    /// </summary>
    internal static class OrderTrackingContactMapper
    {
        /// <summary>
        /// Paketi veren / alan taraf: ad teslimat adresindeki alıcı, yoksa üye adı; adres, semt, il/ilçe ve telefon
        /// teslimat adresinden, e-posta üyeden okunur.
        /// </summary>
        internal static OrderTrackingCustomerContactResponse ToContact(OrderTrackingProviderOrder order)
        {
            var address = order.DeliveryAddress;

            return new OrderTrackingCustomerContactResponse(
                address?.RecipientName ?? order.CustomerName,
                address?.FullAddress,
                address?.Neighborhood,
                address?.City,
                address?.District,
                address?.PostalCode,
                address?.Phone,
                order.CustomerEmail);
        }
    }
}
