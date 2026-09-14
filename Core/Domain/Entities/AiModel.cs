using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class AiModel : BaseEntity
    {
        public Guid AiProviderId { get; set; }
        public int PriorityOrder { get; set; }
        public string Name { get; set; }
        public string ModelCode { get; set; }
        public int? InputTokenLimit { get; set; }
        public int? OutputTokenLimit { get; set; }
        public int? ContextWindow { get; set; }
        public decimal? InputPrice { get; set; }
        public decimal? OutputPrice { get; set; }
        public bool IsBlocked { get; set; }
        public virtual AiProvider AiProvider { get; set; }
        public virtual ICollection<AiSetting> AiSettings { get; set; }
    }
}
