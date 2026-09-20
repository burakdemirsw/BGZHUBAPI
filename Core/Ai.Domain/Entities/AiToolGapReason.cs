using System.Collections.Generic;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Tool yetersizliği türü kataloğu. Code, Domain.Enums.AiToolGapReasonCode değeridir; IsActive=false olan tür kaydedilmez.
    /// </summary>
    public class AiToolGapReason : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public int SortOrder { get; set; }

        public virtual ICollection<AiToolGap> AiToolGaps { get; set; } = [];
    }
}
