using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Entegrasyon türü tanımı (WHATSAPP, INSTAGRAM, TELEGRAM vb.)
    /// </summary>
    public class IntegrationType : BaseEntity
    {
        public string IntegrationTypeCode { get; set; }
        public string Name { get; set; }
        public string? Description { get; set; }
        public bool IsBlocked { get; set; }
        public virtual ICollection<Integration> Integrations { get; set; }
    }
}
