using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Kısayol tipleri (Genel, Kargo, İade vb.)
    /// </summary>
    public class ShortcutType : BaseEntity
    {
        public Guid UserId { get; set; }
        public string Name { get; set; }
        public string? Description { get; set; }
        public string? ColorCode { get; set; }
        public bool IsBlocked { get; set; }

        public virtual User User { get; set; }
        public virtual ICollection<Shortcut> Shortcuts { get; set; }
    }
}
