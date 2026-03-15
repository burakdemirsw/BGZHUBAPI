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
        public string Name { get; set; }
        public string Url { get; set; }
        public bool IsBlocked { get; set; }
        public virtual Integration Integration { get; set; }
        public virtual IntegrationConnectionType ConnectionType { get; set; }
    }
}
