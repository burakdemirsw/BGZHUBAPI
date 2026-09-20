using System;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Konuşma-Segment ilişki tablosu (N:N)
    /// </summary>
    public class ConversationSegment : BaseEntity
    {
        public Guid ConversationId { get; set; }
        public Guid SegmentId { get; set; }
        public Guid CompanyId { get; set; }

        // Navigation
        public virtual Conversation? Conversation { get; set; }
        public virtual Segment? Segment { get; set; }
        public virtual Company Company { get; set; }
    }
}
