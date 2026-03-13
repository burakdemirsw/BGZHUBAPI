using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class ItemDescription : BaseEntity
    {
        public Guid ItemId { get; set; }
        public string LangCode { get; set; }
        public string Description { get; set; }

        public virtual Item Item { get; set; }
    }
}
