using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    public class CompanyExtension : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid ExtensionId { get; set; }
        public bool IsEnabled { get; set; } = true;
        /// <summary>AI Sohbet'te kullanılsın mı; kapalıysa eklenti açık kalır ama sohbette görünmez, AI ondan bilgi almaz.</summary>
        public bool IsChatEnabled { get; set; } = true;
        public int Priority { get; set; }

        public virtual Company Company { get; set; }
        public virtual ExtensionDefinition Extension { get; set; }
    }
}
