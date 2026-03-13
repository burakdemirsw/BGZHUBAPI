using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class ItemPrice : BaseEntity
    {
        public Guid ItemId { get; set; }
        public Guid PriceTypeId { get; set; }
        public decimal Price { get; set; }
        public string CurrencyCode { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Item Item { get; set; }
        public virtual ItemPriceType PriceType { get; set; }
    }
}
