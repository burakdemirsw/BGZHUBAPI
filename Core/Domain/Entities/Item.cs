using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class Item : BaseEntity
    {
        public Guid IntegrationId { get; set; }
        public string Name { get; set; }
        public string ItemCode { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Integration Application { get; set; }
        public virtual ICollection<ItemDescription> ItemDescriptions { get; set; }
        public virtual ICollection<ItemPrice> ItemPrices { get; set; }
    }
}
