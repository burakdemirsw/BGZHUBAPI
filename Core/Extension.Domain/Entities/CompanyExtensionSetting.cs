using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    public class CompanyExtensionSetting : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid ExtensionId { get; set; }
        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;

        public virtual Company Company { get; set; }
        public virtual ExtensionDefinition Extension { get; set; }
    }
}
