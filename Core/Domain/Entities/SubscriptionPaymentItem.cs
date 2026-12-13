using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>Ödemeyle alınan lisans (dbo.SubscriptionPaymentItems); bir ödemede birden çok uygulama lisansı alınabilir.</summary>
    public class SubscriptionPaymentItem : BaseEntity
    {
        public Guid PaymentId { get; set; }
        public Guid PlanId { get; set; }

        /// <summary>Ödeme onaylanınca başlayan ya da uzayan abonelik.</summary>
        public Guid? SubscriptionId { get; set; }

        /// <summary>Ödeme anındaki liste fiyatı (SubscriptionPayment.ListCurrency, KDV hariç).</summary>
        public decimal ListPrice { get; set; }
    }
}
