using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Mesaj kısayolları (/iade, /kargo vb.)
    /// </summary>
    public class Shortcut : BaseEntity
    {
        public Guid UserId { get; set; }
        public Guid CompanyId { get; set; }
        public Guid? ShortcutTypeId { get; set; }
        public string Name { get; set; }
        public string ShortCode { get; set; }
        public string Content { get; set; }
        public bool IsShared { get; set; }
        public bool IsBlocked { get; set; }

        public virtual User User { get; set; }
        public virtual Company Company { get; set; }
        public virtual ShortcutType? ShortcutType { get; set; }
    }
}
