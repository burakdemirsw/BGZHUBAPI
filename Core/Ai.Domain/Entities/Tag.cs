using System;
using System.Collections.Generic;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Kullanıcının oluşturduğu etiket.
    /// </summary>
    public class Tag : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid CompanyId { get; set; }
        public string Name { get; set; }
        public string? ColorCode { get; set; }
        public bool IsBlocked { get; set; }
        public virtual User User { get; set; }
        public virtual Company Company { get; set; }
        public virtual ICollection<ConversationTag> ConversationTags { get; set; }
    }
}
