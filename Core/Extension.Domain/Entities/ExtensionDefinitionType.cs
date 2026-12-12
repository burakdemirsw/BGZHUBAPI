using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>Eklenti ile bağlantı tipi arasındaki bağ (çapraz tablo); eklenti + tip tekildir.</summary>
    public class ExtensionDefinitionType : BaseEntity
    {
        public Guid ExtensionId { get; set; }

        /// <summary>dbo.ExtensionTypes (Code)</summary>
        public string TypeCode { get; set; } = string.Empty;

        public virtual ExtensionDefinition Extension { get; set; } = null!;
        public virtual ExtensionType Type { get; set; } = null!;
    }
}
