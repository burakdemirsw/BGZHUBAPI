using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Entegrasyon bağlantısı (XML URL, API endpoint vb.)
    /// </summary>
    public class IntegrationConnection : BaseEntity
    {
        public Guid? UserId { get; set; }
        public Guid CompanyId { get; set; }
        public Guid IntegrationUserId { get; set; }
        public Guid ConnectionTypeId { get; set; }
        public string Name { get; set; }
        public string Url { get; set; }
        public bool IsBlocked { get; set; }

        // Navigation
        public virtual User? User { get; set; }
        public virtual Company Company { get; set; }
        public virtual IntegrationUser IntegrationUser { get; set; }
        public virtual IntegrationConnectionType ConnectionType { get; set; }
    }
}
