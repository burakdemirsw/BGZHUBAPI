using System;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Kullanıcının AI Sohbet listesini ayırdığı bölüm (dbo.ConversationSections). Kişiye özeldir, başkası görmez.
    /// </summary>
    public class ConversationSection : BaseEntity
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
