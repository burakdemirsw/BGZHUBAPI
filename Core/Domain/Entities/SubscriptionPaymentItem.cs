using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Ödemenin satırı (dbo.SubscriptionPaymentItems): lisans ya da AI kredisi. Bir ödemede birden çok lisans ve kredi birlikte
    /// alınabilir. Kod ve ad ödeme anındaki hâliyle saklanır; lisans sonradan değişse de ödeme kaydı değişmez.
    /// </summary>
    public class SubscriptionPaymentItem : BaseEntity
    {
        public Guid PaymentId { get; set; }

        /// <summary>Alınan lisans; AI kredisi satırında boş.</summary>
        public Guid? PlanId { get; set; }
        public string? ProductCode { get; set; }
        public string? ProductName { get; set; }

        /// <summary>Ödeme onaylanınca başlayan ya da uzayan abonelik.</summary>
        public Guid? SubscriptionId { get; set; }

        /// <summary>Ödeme anındaki liste fiyatı (ListCurrency, KDV hariç).</summary>
        public decimal ListPrice { get; set; }
        public string? ListCurrency { get; set; }

        /// <summary>Satırın KDV hariç TL tutarı; elle yazılan ödemede (tutar toplam girilir) boş.</summary>
        public decimal? NetAmount { get; set; }
    }
}
