using System.Collections.Generic;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Eklentinin bağlantı tipi (API, Webhook, MCP ...). Kategori eklentinin ne olduğunu (pazaryeri, kargo ...),
    /// tip nasıl bağlandığını söyler; bir eklenti birden çok tipe sahip olabilir (Ticimax: API + Webhook).
    /// Eklenti tipe <see cref="ExtensionDefinitionType.TypeCode"/> ile, bu tablonun <see cref="Code"/> alanından bağlanır.
    /// </summary>
    public class ExtensionType : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual ICollection<ExtensionDefinitionType> ExtensionDefinitionTypes { get; set; } = [];
    }
}
