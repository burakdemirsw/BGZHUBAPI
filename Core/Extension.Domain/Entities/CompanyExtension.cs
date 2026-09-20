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
        public int Priority { get; set; }

        public virtual Company Company { get; set; }
        public virtual ExtensionDefinition Extension { get; set; }
    }
}
