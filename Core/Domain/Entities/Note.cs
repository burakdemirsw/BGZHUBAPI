using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Kullanıcının oluşturduğu not.
    /// </summary>
    public class Note : BaseEntity
    {
        public Guid UserId { get; set; }
        public string NoteText { get; set; }
        public bool IsBlocked { get; set; }
        public virtual User User { get; set; }
        public virtual ICollection<ConversationNote> ConversationNotes { get; set; }
    }
}
