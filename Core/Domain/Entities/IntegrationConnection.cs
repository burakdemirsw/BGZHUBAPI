using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Entegrasyon bağlantısı (XML URL, API endpoint vb.)
    /// </summary>
    public class IntegrationConnection : BaseEntity
    {
        public Guid IntegrationId { get; set; }
        public Guid ConnectionTypeId { get; set; }
        public Guid? CompanyId { get; set; }
        public string Name { get; set; }
        public string Url { get; set; }
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual Integration Integration { get; set; }
        public virtual IntegrationConnectionType ConnectionType { get; set; }
        public virtual Company? Company { get; set; }
    }
}
