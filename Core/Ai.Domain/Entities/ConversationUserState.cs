using System;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Sohbetin kullanıcıya özel durumu (dbo.ConversationUserStates). Sohbetler firmada ortaktır, sabitleme ve bölüm değildir.
    /// Sabitlenmemiş ve bölümsüz sohbetin satırı yoktur.
    /// </summary>
    public class ConversationUserState
    {
        public Guid UserId { get; set; }
        public Guid ConversationId { get; set; }
        public bool IsPinned { get; set; }
        public Guid? SectionId { get; set; }
    }
}
