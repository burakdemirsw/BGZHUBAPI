using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Entegrasyon bağlantı türü (XML_URL, REST_API, WEBHOOK vb.)
    /// </summary>
    public class IntegrationConnectionType : BaseEntity
    {
        public string ConnectionTypeCode { get; set; }
        public string Name { get; set; }
        public string? Description { get; set; }
        public bool IsBlocked { get; set; }
        public virtual ICollection<IntegrationConnection> IntegrationConnections { get; set; }
    }
}
